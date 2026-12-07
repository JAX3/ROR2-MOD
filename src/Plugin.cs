using BepInEx;
using BepInEx.Configuration;
using R2API;
using RoR2;
using UnityEngine;

namespace MyRoR2Mod
{
    [BepInDependency(ItemAPI.PluginGUID)]
    [BepInDependency(LanguageAPI.PluginGUID)]
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        // Keep these in sync with thunderstore/manifest.json
        public const string PluginAuthor = "YourName";
        public const string PluginName = "MyRoR2Mod";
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
            GlobalEventManager.onCharacterDeathGlobal += OnCharacterDeath;

            Log.Info($"{PluginName} {PluginVersion} loaded.");
        }

        private void OnDestroy()
        {
            GlobalEventManager.onCharacterDeathGlobal -= OnCharacterDeath;
        }

        private static void OnCharacterDeath(DamageReport report)
        {
            if (!LogKills.Value || report?.attackerMaster == null) return;
            if (report.attackerMaster.playerCharacterMasterController == null) return;

            Log.Info($"Player killed {report.victimBody?.GetDisplayName() ?? "something"}");
        }

        // Debug helper: press F2 in a run to spawn a random tier-1 item in front of you.
        private void Update()
        {
            if (!Input.GetKeyDown(KeyCode.F2)) return;
            var body = PlayerCharacterMasterController.instances.Count > 0
                ? PlayerCharacterMasterController.instances[0].master.GetBody()
                : null;
            if (body == null || Run.instance == null) return;

            var drop = Run.instance.availableTier1DropList[
                Random.Range(0, Run.instance.availableTier1DropList.Count)];
            var info = new GenericPickupController.CreatePickupInfo
            {
                pickup = new UniquePickup(drop),
                position = body.transform.position,
                rotation = Quaternion.identity,
            };
            PickupDropletController.CreatePickupDroplet(
                info, body.transform.position, body.transform.forward * 20f);
        }
    }
}
