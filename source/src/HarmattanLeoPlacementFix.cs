using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using SideLoader;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class HarmattanLeoPlacementFix
    {
        const string LeoUid = "com.firehint.Leo";
        const string Harmattan = "Harmattan";
        // SideLoader uses one scene for the town, inn and academy. These are
        // stationary dialogue and training actors, including both blood magic variants.
        static readonly HashSet<string> Residents = new HashSet<string>(StringComparer.Ordinal)
        {
            LeoUid, "com.marcus.Ralph", "AntiquePlateauChef-stormcancer",
            "ArcanistTrainer", "WeaponResearcher-johbenji", "iggy.harmattan.gossip",
            "iggy.trainer.harmattan.apothecary", "iggy.trainer.harmattan.spellslinger",
            "com.llamamage.bloodmage.trainer", "llamamage.bloodwitch.stormcancer.revamped"
        };
        static ManualLogSource log;

        internal static void Install(ManualLogSource logger)
        {
            log = logger;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.HarmattanResidents");
            try
            {
                var load = AccessTools.DeclaredMethod(typeof(CustomCharacters), "LoadCharactersFromSave",
                    new[] { typeof(SL_CharacterSaveData[]) });
                var save = AccessTools.DeclaredMethod(typeof(SL_CharacterSaveData), "FromSpawnInfo",
                    new[] { typeof(CustomSpawnInfo) });
                var spawn = AccessTools.DeclaredMethod(typeof(SL_Character), "INTERNAL_OnSpawn",
                    new[] { typeof(Character), typeof(string), typeof(bool) });
                if (load == null || !load.IsStatic || load.ReturnType != typeof(void) ||
                    save == null || !save.IsStatic || save.ReturnType != typeof(SL_CharacterSaveData) ||
                    spawn == null || spawn.IsStatic || spawn.ReturnType != typeof(void))
                    throw new InvalidOperationException("Unexpected SideLoader character signatures.");
                harmony.Patch(load, prefix: new HarmonyMethod(typeof(HarmattanLeoPlacementFix), "BeforeLoad"));
                harmony.Patch(save, postfix: new HarmonyMethod(typeof(HarmattanLeoPlacementFix), "AfterSave"));
                harmony.Patch(spawn, postfix: new HarmonyMethod(typeof(HarmattanLeoPlacementFix), "AfterSpawn"));
                log.LogInfo("Harmattan trainer protection and saved placement repair ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Harmattan trainer repair inactive: " + error.Message);
            }
        }

        static bool Resident(SL_Character template, string id)
        {
            return template is SL_CharacterTrainer && template.UID == id && Residents.Contains(id)
                && template.SceneToSpawn == Harmattan && template.SaveType == CharSaveType.Scene
                && template.Faction == Character.Factions.NONE && template.Health.GetValueOrDefault() > 0f
                && !template.DestroyOnDeath && !template.LootableOnDeath;
        }

        static void AfterSpawn(SL_Character __instance, Character __0)
        {
            if (!__0 || __0.OwnerPlayerSys || !Residents.Contains(__instance.UID) ||
                SceneManagerHelper.ActiveSceneName != Harmattan || !Resident(__instance, (string)__0.UID)
                || __0.Faction != Character.Factions.NONE || !__0.IsAI) return;
            // Use the game's NPC damage protection. Never patch global combat or death handlers.
            __0.QuestInvicibility = true;
        }

        static void BeforeLoad(SL_CharacterSaveData[] __0)
        {
            if (__0 == null || PhotonNetwork.isNonMasterClientInRoom ||
                SceneManagerHelper.ActiveSceneName != Harmattan) return;
            foreach (var record in __0) Repair(record, true);
        }

        static void AfterSave(SL_CharacterSaveData __result)
        {
            if (__result == null || !Residents.Contains(__result.TemplateUID) ||
                PhotonNetwork.isNonMasterClientInRoom || SceneManagerHelper.ActiveSceneName != Harmattan) return;
            Repair(__result, false);
        }

        // A stale death flag puts the model in a dead pose even at positive HP.
        // Zero health alone can send a fresh death event after the scene loads.
        // Repair the host's in-memory record before either field reaches SideLoader's
        // delayed restore, and before a damaged record can be written back.
        static void Repair(SL_CharacterSaveData record, bool loading)
        {
            SL_Character template;
            if (record == null || record.SaveType != CharSaveType.Scene ||
                record.CharacterUID != record.TemplateUID || !Residents.Contains(record.TemplateUID) ||
                !string.IsNullOrEmpty(record.FollowTargetUID) ||
                !CustomCharacters.Templates.TryGetValue(record.TemplateUID, out template) ||
                !Resident(template, record.TemplateUID)) return;

            bool down = record.WasDead || !(record.Health > 0f) || float.IsInfinity(record.Health);
            // A gear bonus can restore health after a knockdown while leaving the
            // body off its mark. Ignore ordinary ground settling on healthy actors.
            bool displaced = (record.Position - template.SpawnPosition).sqrMagnitude > 0.25f;
            if (down || displaced || record.TemplateUID == LeoUid)
                record.Position = template.SpawnPosition;
            if (down)
            {
                record.WasDead = false;
                record.Health = template.Health.Value;
            }
            if (down || displaced)
                log.LogInfo("Harmattan repaired " + record.TemplateUID + (loading ? " on load" : " on save")
                    + ", down=" + down + ", displaced=" + displaced + ".");
        }
    }
}