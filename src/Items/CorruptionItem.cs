using System.Collections.Generic;
using BepInEx.Configuration;
using R2API;
using RoR2;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace ShardOfCorruption.Items
{
    /// <summary>
    /// Shard of Corruption (uncommon item).
    /// On hit: chance to inflict Corruption, a damage-over-time effect dealing a percentage of the
    /// hit's damage in total. Every Corruption tick also splashes the same damage onto nearby enemies.
    /// </summary>
    internal static class CorruptionItem
    {
        public static ItemDef ItemDef { get; private set; }
        public static BuffDef CorruptionBuff { get; private set; }
        public static DotController.DotIndex CorruptionDot { get; private set; }

        // Tuning (all configurable in BepInEx/config/<GUID>.cfg)
        private static ConfigEntry<float> ProcChance;
        private static ConfigEntry<float> ProcChancePerStack;
        private static ConfigEntry<float> TotalDamage;
        private static ConfigEntry<float> Duration;
        private static ConfigEntry<float> TickInterval;
        private static ConfigEntry<float> SpreadRadius;
        private static ConfigEntry<float> SpreadRadiusPerStack;
        private static ConfigEntry<float> PullSpeed;
        private static ConfigEntry<float> BossPullMultiplier;
        private static ConfigEntry<float> PullMinDistance;

        // Corruption purple, used for the buff icon tint
        private static readonly Color CorruptionColor = new Color(0.55f, 0.15f, 0.85f);

        private static readonly List<HurtBox> SpreadTargets = new List<HurtBox>();

        public static void Init(ConfigFile config)
        {
            BindConfig(config);
            CreateBuff();
            CreateDot();
            CreateItem();
            AddLanguage();

            GlobalEventManager.onServerDamageDealt += OnServerDamageDealt;
        }

        private static void BindConfig(ConfigFile config)
        {
            const string section = "Shard of Corruption";
            ProcChance = config.Bind(section, "ProcChance", 10f, "Percent chance on hit to inflict Corruption with one stack of the item.");
            ProcChancePerStack = config.Bind(section, "ProcChancePerStack", 10f, "Extra percent chance per additional stack.");
            TotalDamage = config.Bind(section, "TotalDamage", 1.25f, "Total Corruption damage as a fraction of the hit that applied it (1.25 = 125%).");
            Duration = config.Bind(section, "Duration", 3f, "How many seconds Corruption lasts.");
            TickInterval = config.Bind(section, "TickInterval", 0.5f, "Seconds between Corruption damage ticks.");
            SpreadRadius = config.Bind(section, "SpreadRadius", 8f, "Radius in metres that each Corruption tick spreads to.");
            SpreadRadiusPerStack = config.Bind(section, "SpreadRadiusPerStack", 2f, "Extra spread radius per additional stack.");
            PullSpeed = config.Bind(section, "PullSpeed", 3f, "Speed (m/s) added each Corruption tick, dragging nearby enemies toward the corrupted enemy. 0 turns the pull off.");
            BossPullMultiplier = config.Bind(section, "BossPullMultiplier", 0.25f, "Pull strength multiplier for bosses and champions.");
            PullMinDistance = config.Bind(section, "PullMinDistance", 2.5f, "Enemies closer than this (metres) to the corrupted enemy are not pulled further.");
        }

        private static void CreateBuff()
        {
            CorruptionBuff = ScriptableObject.CreateInstance<BuffDef>();
            CorruptionBuff.name = "bdCorruption";
            CorruptionBuff.buffColor = CorruptionColor;
            CorruptionBuff.canStack = true;
            CorruptionBuff.isDebuff = true;
            CorruptionBuff.isHidden = false;
            CorruptionBuff.iconSprite = Assets.LoadSprite("buff-icon.png"); // white glyph, tinted by buffColor
            ContentAddition.AddBuffDef(CorruptionBuff);
        }

        private static void CreateDot()
        {
            CorruptionDot = DotAPI.RegisterDotDef(new DotController.DotDef
            {
                interval = TickInterval.Value,
                damageCoefficient = 1f, // scaled per application via damageMultiplier
                damageColorIndex = DamageColorIndex.Void,
                associatedBuff = CorruptionBuff,
                resetTimerOnAdd = false,
            });
        }

        private static void CreateItem()
        {
            ItemDef = ScriptableObject.CreateInstance<ItemDef>();
            ItemDef.name = "CORRUPTIONSHARD";
            ItemDef.nameToken = "CORRUPTIONSHARD_NAME";
            ItemDef.pickupToken = "CORRUPTIONSHARD_PICKUP";
            ItemDef.descriptionToken = "CORRUPTIONSHARD_DESC";
            ItemDef.loreToken = "CORRUPTIONSHARD_LORE";
            SetGreenTier(ItemDef);
            ItemDef.tags = new[] { ItemTag.Damage };
            ItemDef.canRemove = true;
            ItemDef.hidden = false;

            // Icon: our own art (art/item-icon.svg). Model: built in code (CorruptionModel.cs).
#pragma warning disable CS0618 // direct sprite/prefab fields are deprecated but still supported for mods
            ItemDef.pickupIconSprite = Assets.LoadSprite("item-icon.png");
            ItemDef.pickupModelPrefab = CorruptionModel.Create();
#pragma warning restore CS0618

            ItemAPI.Add(new CustomItem(ItemDef, new ItemDisplayRuleDict(null)));
        }

        /// <summary>
        /// Green (uncommon, Tier 2). The tier enum is always set, so the item stays green even if the
        /// vanilla tier asset ever moves; the asset is attached too when it can be found.
        /// </summary>
        private static void SetGreenTier(ItemDef itemDef)
        {
            itemDef.tier = ItemTier.Tier2;
            try
            {
                var tierDef = Addressables.LoadAssetAsync<ItemTierDef>("RoR2/Base/Common/Tier2Def.asset").WaitForCompletion();
                if (tierDef != null) itemDef._itemTierDef = tierDef;
            }
            catch (System.Exception e)
            {
                Log.Warning($"Could not load Tier2Def, falling back to ItemTier.Tier2: {e.Message}");
            }
        }

        private static void AddLanguage()
        {
            string pct(float f) => (f * 100f).ToString("0.#") + "%";

            LanguageAPI.Add("CORRUPTIONSHARD_NAME", "Shard of Corruption");
            LanguageAPI.Add("CORRUPTIONSHARD_PICKUP", "Chance on hit to Corrupt enemies. Corruption spreads to nearby enemies and drags them together.");
            LanguageAPI.Add("CORRUPTIONSHARD_DESC",
                $"<style=cIsDamage>{ProcChance.Value:0.#}%</style> <style=cStack>(+{ProcChancePerStack.Value:0.#}% per stack)</style> chance on hit to " +
                $"<style=cIsVoid>Corrupt</style> enemies for <style=cIsDamage>{pct(TotalDamage.Value)}</style> TOTAL damage over {Duration.Value:0.#}s. " +
                $"Each Corruption tick also strikes enemies within <style=cIsDamage>{SpreadRadius.Value:0.#}m</style> " +
                $"<style=cStack>(+{SpreadRadiusPerStack.Value:0.#}m per stack)</style>" +
                (PullSpeed.Value > 0f ? " and <style=cIsUtility>slowly drags them toward the corrupted enemy</style>." : "."));
            LanguageAPI.Add("CORRUPTIONSHARD_LORE", "It hums when held, and the hum is never quite the same twice.");
        }

        private static void OnServerDamageDealt(DamageReport report)
        {
            var attacker = report.attackerBody;
            var victim = report.victimBody;
            if (attacker == null || victim == null || attacker.inventory == null) return;

            int stacks = attacker.inventory.GetItemCountEffective(ItemDef);
            if (stacks <= 0) return;

            // A Corruption tick: spread it. Spread damage has no dotIndex, so it can't chain further.
            if (report.dotType == CorruptionDot)
            {
                SpreadTick(report, attacker, victim, stacks);
                return;
            }

            // Only direct hits with a proc coefficient can apply Corruption
            var damageInfo = report.damageInfo;
            if (damageInfo.procCoefficient <= 0f || damageInfo.dotIndex != DotController.DotIndex.None) return;

            float chance = (ProcChance.Value + ProcChancePerStack.Value * (stacks - 1)) * damageInfo.procCoefficient;
            if (!Util.CheckRoll(chance, attacker.master)) return;

            ApplyCorruption(attacker, victim, damageInfo.damage * TotalDamage.Value, report.damageInfo.procChainMask);
        }

        private static void ApplyCorruption(CharacterBody attacker, CharacterBody victim, float totalDamage, ProcChainMask procChainMask)
        {
            // Tick damage = attacker.damage * damageCoefficient(1) * damageMultiplier.
            // Choose damageMultiplier so the ticks add up to totalDamage.
            float ticks = Mathf.Max(1f, Duration.Value / TickInterval.Value);
            float damageMultiplier = totalDamage / (ticks * Mathf.Max(attacker.damage, 0.01f));

            var info = new InflictDotInfo
            {
                attackerObject = attacker.gameObject,
                victimObject = victim.gameObject,
                dotIndex = CorruptionDot,
                duration = Duration.Value,
                damageMultiplier = damageMultiplier,
                procChainMask = procChainMask,
            };
            DotController.InflictDot(ref info);
        }

        private static void SpreadTick(DamageReport report, CharacterBody attacker, CharacterBody victim, int stacks)
        {
            float radius = SpreadRadius.Value + SpreadRadiusPerStack.Value * (stacks - 1);
            TeamIndex team = attacker.teamComponent ? attacker.teamComponent.teamIndex : TeamIndex.Player;

            SpreadTargets.Clear();
            new SphereSearch
            {
                origin = victim.corePosition,
                radius = radius,
                mask = LayerIndex.entityPrecise.mask,
                queryTriggerInteraction = QueryTriggerInteraction.UseGlobal,
            }
            .RefreshCandidates()
            .FilterCandidatesByHurtBoxTeam(TeamMask.GetEnemyTeams(team))
            .FilterCandidatesByDistinctHurtBoxEntities()
            .GetHurtBoxes(SpreadTargets);

            foreach (var hurtBox in SpreadTargets)
            {
                var health = hurtBox.healthComponent;
                if (health == null || health == report.victim || !health.alive) continue;

                health.TakeDamage(new DamageInfo
                {
                    attacker = attacker.gameObject,
                    damage = report.damageInfo.damage,
                    position = hurtBox.transform.position,
                    procCoefficient = 0f,          // spread damage never procs items
                    crit = false,
                    damageColorIndex = DamageColorIndex.Void,
                    damageType = DamageType.DoT,
                });

                if (health.alive) PullToward(health, victim.corePosition);
            }
            SpreadTargets.Clear();
        }

        /// <summary>
        /// Gently drags an enemy toward a corrupted enemy. The force is scaled by the target's mass so
        /// light and heavy enemies drift at a similar, slow speed; bosses get a reduced pull.
        /// </summary>
        private static void PullToward(HealthComponent target, Vector3 destination)
        {
            if (PullSpeed.Value <= 0f) return;
            var body = target.body;
            if (body == null) return;

            Vector3 toCenter = destination - body.corePosition;
            toCenter.y *= 0.5f; // mostly horizontal, so ground enemies slide rather than hop
            float distance = toCenter.magnitude;
            if (distance < PullMinDistance.Value) return;

            float mass = body.characterMotor ? body.characterMotor.mass
                       : body.rigidbody ? body.rigidbody.mass
                       : 1f;
            float speed = PullSpeed.Value * (body.isChampion || body.isBoss ? BossPullMultiplier.Value : 1f);

            target.TakeDamageForce(toCenter / distance * speed * mass, true, false);
        }
    }
}
