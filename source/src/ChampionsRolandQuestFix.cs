using System;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using NodeCanvas.Tasks.Conditions;
using UnityEngine.SceneManagement;

namespace AetherialEndeavorsFixes
{
    internal static class ChampionsRolandQuestFix
    {
        const string Temple = "Emercar_Dungeon3";
        const string NativeHorror = "NIxgJCDhDE2HlcU1YhW0Ww";
        const string Mission = "L6R48GY_4EWHtfYaKmDQzw";
        const string TempleStage = "01sMkCRYLkeAt240uYWh9Q";
        const string TempleDone = "NnHjOjUtcE2DKAJpKjSOFw";
        const string HorrorDeath = "_0_Ewk9bTUe9E1G5RzfGog";
        const string RolandWarp = "VCk1z-Hnu0al3Jq-Hzdb6A";

        internal static void Install(string managed, ManualLogSource log)
        {
            if (!Chainloader.PluginInfos.ContainsKey("Elatt.Champions") || !DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.ChampionsRolandQuest");
            try
            {
                harmony.Patch(AccessTools.DeclaredMethod(typeof(QuestEventOnDeath), "OnDeath"),
                    prefix: new HarmonyMethod(typeof(ChampionsRolandQuestFix), "AllowQuestDeath"));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(Condition_QuestEventOccured), "OnCheck"),
                    postfix: new HarmonyMethod(typeof(ChampionsRolandQuestFix), "RequireTempleQuest"));
                log.LogInfo("Champions of Elatt Roland quest isolation ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Champions of Elatt Roland quest isolation could not start. " + error);
            }
        }

        static bool AllowQuestDeath(QuestEventOnDeath __instance, QuestEventReference ___m_questEventRef)
        {
            // The mod records its own lurker kill separately. Only the original quest actor
            // may publish the inherited vanilla death event, including during the quest.
            if (___m_questEventRef == null || ___m_questEventRef.EventUID != HorrorDeath) return true;
            var actor = __instance.GetComponent<Character>();
            return actor && (string)actor.UID == NativeHorror;
        }

        static void RequireTempleQuest(Condition_QuestEventOccured __instance, ref bool __result)
        {
            if (!__result || __instance.QuestEventRef == null) return;
            var uid = __instance.QuestEventRef.EventUID;
            if (uid != HorrorDeath && uid != RolandWarp) return;
            var agent = __instance.ownerSystem == null ? null : __instance.ownerSystem.agent;
            if (!agent || agent.gameObject.scene.name != Temple) return;

            // Ignore an old out-of-quest death or warp flag in the temple's two scene controllers.
            // Dialogue and quest checks elsewhere still see their original event state.
            var name = agent.gameObject.name;
            if (name != "Tree Behavior UNPC (Warp)" && name != "Tree Behavior UNPC") return;
            var events = QuestEventManager.Instance;
            __result = events && events.GetEventCurrentStack(Mission) > 0 &&
                events.GetEventCurrentStack(TempleStage) > 0 && events.GetEventCurrentStack(TempleDone) <= 0;
        }
    }
}
