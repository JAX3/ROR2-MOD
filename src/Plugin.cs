using BepInEx;
using BepInEx.Configuration;
using ShardOfCorruption.Items;
using R2API;
using R2API.ContentManagement;
using RoR2;
using System.Security;
using System.Security.Permissions;
using UnityEngine;
using UnityEngine.Networking;

// The game reference assemblies are publicized (private members made public at compile time).
// These two attributes let the mod actually touch those members at runtime; without them the game
// throws FieldAccessException (e.g. on ItemDef._itemTierDef).
[module: UnverifiableCode]
#pragma warning disable CS0618 // SecurityAction.RequestMinimum is obsolete but still required by Unity's Mono
[assembly: SecurityPermission(SecurityAction.RequestMinimum, SkipVerification = true)]
#pragma warning restore CS0618

namespace ShardOfCorruption
{
    [BepInDependency(ItemAPI.PluginGUID)]
    [BepInDependency(LanguageAPI.PluginGUID)]
    [BepInDependency(DotAPI.PluginGUID)]
    [BepInDependency(R2APIContentManager.PluginGUID)]
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        // Keep these in sync with thunderstore/manifest.json
        public const string PluginAuthor = "JAX3";
        public const string PluginName = "ShardOfCorruption";
        public const string PluginVersion = "0.1.0";
        public const string PluginGUID = PluginAuthor + "." + PluginName;

        internal static ConfigEntry<bool> LogKills;

        public void Awake()
        {
            Log.Init(Logger);

            LogKills = Config.Bind("General", "LogKills", true,
                "Write a log line every time a player kills something.");

            // Example event subscription: runs whenever any character dies.
            // For deeper changes, use MMHOOK hooks, e.g. On.RoR2.CharacterBody.RecalculateStats += ...
            GlobalEventManager.onDeathProcServer += OnCharacterDeath;

            CorruptionItem.Init(Config);

            Log.Info($"{PluginName} {PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            GlobalEventManager.onDeathProcServer -= OnCharacterDeath;
        }

        private static void OnCharacterDeath(DamageReport report)
        {
            if (!LogKills.Value || report?.attackerMaster == null) return;
            if (report.attackerMaster.playerCharacterMasterController == null) return;

            Log.Info($"Player killed {report.victimBody?.GetDisplayName() ?? "something"}");
        }

        // Debug helpers (host only): F2 drops a random white item, F3 drops a Shard of Corruption.
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F2) && Run.instance != null && Run.instance.availableTier1DropList.Count > 0)
            {
                var list = Run.instance.availableTier1DropList;
                DropInFrontOfPlayer(list[Random.Range(0, list.Count)]);
            }
            else if (Input.GetKeyDown(KeyCode.F3))
            {
                DropInFrontOfPlayer(PickupCatalog.FindPickupIndex(CorruptionItem.ItemDef.itemIndex));
            }
        }

        private static void DropInFrontOfPlayer(PickupIndex pickupIndex)
        {
            if (Run.instance == null || !NetworkServer.active) return;
            var body = PlayerCharacterMasterController.instances.Count > 0
                ? PlayerCharacterMasterController.instances[0].master.GetBody()
                : null;
            if (body == null) return;

            var info = new GenericPickupController.CreatePickupInfo
            {
                pickup = new UniquePickup(pickupIndex),
                position = body.transform.position,
                rotation = Quaternion.identity,
            };
            PickupDropletController.CreatePickupDroplet(
                info, body.transform.position, body.transform.forward * 20f);
        }
    }
}
