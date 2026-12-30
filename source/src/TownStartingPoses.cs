using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using SideLoader;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class TownStartingPoses
    {
        const string SideLoaderHash = "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052";
        const string Mark = "com.ice.Mark";
        static readonly Dictionary<string,string> Towns = new Dictionary<string,string>(StringComparer.Ordinal)
        {
            { Mark, "CierzoNewTerrain" },
            { "iggy.cierzo.gossip", "CierzoNewTerrain" },
            { "iggy.berg.gossip", "Berg" },
            { "iggy.harmattan.gossip", "Harmattan" },
            { "iggy.levant.gossip", "Levant" },
            { "iggy.monsoon.gossip", "Monsoon" },
            { "llamamage.bloodwitch.stormcancer.revamped", "Harmattan" }
        };

        internal static void Install(ManualLogSource log)
        {
            try
            {
                var type = RoutineModDiagnostics.FindType("SideLoader", "SideLoader.SL_Character", SideLoaderHash);
                if (type == null || !DonorSceneFixes.SupportedGame(BepInEx.Paths.ManagedPath)) return;
                var pose = AccessTools.DeclaredMethod(type, "DelayedSetPose", new[] {typeof(Character)});
                if (pose == null || pose.ReturnType != typeof(IEnumerator)) return;
                new Harmony("Outwardz.AetherialEndeavorsFixes.TownStartingPoses").Patch(pose,
                    postfix: new HarmonyMethod(typeof(TownStartingPoses), "CheckStartingPose"));
                log.LogInfo("Town trainer starting poses ready for SideLoader 3.8.4.");
            }
            catch (Exception ex) { log.LogWarning("Town starting poses unchanged: " + ex.Message); }
        }

        // Only the local spawn routine. SideLoader schedules it before assigning faction
        // and equipment. Recheck the live character after the original initial delay.
        static void CheckStartingPose(SL_Character __instance, Character __0, ref IEnumerator __result)
        {
            string town;
            if (__result == null || !__0 || __0.OwnerPlayerSys || __instance.UID == null ||
                !Towns.TryGetValue(__instance.UID, out town) || town != __instance.SceneToSpawn ||
                __instance.SaveType != CharSaveType.Scene || !__instance.StartSheathed ||
                __instance.Faction != Character.Factions.NONE || (string)__0.UID != __instance.UID) return;
            var pose = __instance.UID == Mark ? Character.SpellCastType.Sit : Character.SpellCastType.Normal;
            if (__instance.StartingPose == pose)
                __result = StartWhenReady(__result, __0, __instance, town, pose);
        }

        static IEnumerator StartWhenReady(IEnumerator original, Character actor, SL_Character template,
                                           string town, Character.SpellCastType pose)
        {
            // Preserve SideLoader's initial wait. The supported iterator only performs
            // a possible unsheathe and a CastSpell after this wait.
            try
            {
                if (!original.MoveNext()) yield break;
                yield return original.Current;
                if (!actor || SceneManagerHelper.ActiveSceneName != town || !actor.gameObject.activeInHierarchy)
                    yield break;

                if (actor.IsAI && !actor.OwnerPlayerSys && actor.Faction == Character.Factions.NONE &&
                    template.StartSheathed && template.StartingPose == pose)
                {
                    // A distant AI can have a stale ground sample on first spawn.
                    // Refresh it once and let LateUpdate resolve falling normally.
                    if (!CanPose(actor) || PhotonNetwork.isNonMasterClientInRoom) yield break;
                    actor.UpdateSlopeCast();
                    // Normal is a soul-detection cast. These speakers already spawn
                    // in neutral idle, so no animation or spell needs to be dispatched.
                    if (pose == Character.SpellCastType.Normal) yield break;
                    yield return null;
                    if (!CanPose(actor) || SceneManagerHelper.ActiveSceneName != town ||
                        template.StartingPose != pose || !template.StartSheathed ||
                        PhotonNetwork.isNonMasterClientInRoom) yield break;
                }
                while (original.MoveNext()) yield return original.Current;
            }
            finally
            {
                var disposable = original as IDisposable;
                if (disposable != null) disposable.Dispose();
            }
        }

        static bool CanPose(Character actor)
        {
            return actor && actor.isActiveAndEnabled && actor.Alive && actor.IsAI &&
                !actor.OwnerPlayerSys && !actor.InCombat && !actor.IsCasting &&
                actor.Faction == Character.Factions.NONE && actor.CurrentSpellCast == Character.SpellCastType.NONE;
        }
    }
}
