using System;
using System.Collections;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using NodeCanvas.BehaviourTrees;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AetherialEndeavorsFixes
{
    internal static class SceneExitFix
    {
        static ManualLogSource log;
        static int returnDepth;
        static int returnEpoch;
        static bool clearingCharacters;
        static bool reportedSquad;
        internal static bool ReturningToMenu { get { return returnDepth > 0; } }

        internal static void Install(string managed, ManualLogSource logger)
        {
            Harmony harmony = null;
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) return;
                log = logger;
                var restart = typeof(NetworkLevelLoader).GetMethod("FinalizeRestart", BindingFlags.Instance | BindingFlags.NonPublic);
                var clear = typeof(CharacterManager).GetMethod("ClearAllCharacters", Type.EmptyTypes);
                var load = typeof(NetworkLevelLoader).GetMethod("BaseLoadLevel", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(int), typeof(float), typeof(bool) }, null);
                if (restart == null || restart.ReturnType != typeof(IEnumerator) || clear == null || load == null)
                    throw new InvalidOperationException("Scene exit API differs from the verified game build.");
                harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.SceneExit");
                harmony.Patch(restart, postfix: new HarmonyMethod(typeof(SceneExitFix), "TrackReturn"));
                harmony.Patch(clear, prefix: new HarmonyMethod(typeof(SceneExitFix), "BeforeClearCharacters"));
                harmony.Patch(load, prefix: new HarmonyMethod(typeof(SceneExitFix), "NewWorldLoad"));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(CharacterCamera), "Update", Type.EmptyTypes),
                    prefix: new HarmonyMethod(typeof(SceneExitFix), "CameraStillAvailable"));
                logger.LogInfo("Scene exit guards ready: stop departing NPC behavior, skip destroyed cameras and track the return-to-menu audio transition.");
            }
            catch (Exception ex)
            {
                if (harmony != null) harmony.UnpatchSelf();
                logger.LogWarning("Scene exit guards inactive; original cleanup retained. " + ex);
                return;
            }
            // Older releases already stop behaviour trees. AISquad.Update is a
            // separate Unity callback and can run after DestroyImmediate.
            var squads = new Harmony("Outwardz.AetherialEndeavorsFixes.DepartingSquads");
            try
            {
                squads.Patch(AccessTools.DeclaredMethod(typeof(AISquad), "Update", Type.EmptyTypes),
                    prefix: new HarmonyMethod(typeof(SceneExitFix), "CanUpdateSquad"));
            }
            catch (Exception ex)
            {
                squads.UnpatchSelf();
                logger.LogWarning("Departing squad guard inactive. " + ex.Message);
            }
        }

        static bool CanUpdateSquad()
        {
            if (!clearingCharacters || !ReturningToMenu) return true;
            if (!reportedSquad)
            {
                reportedSquad = true;
                if (log != null) log.LogInfo("Skipped departing squad updates during return-to-menu character cleanup.");
            }
            return false;
        }

        static bool CameraStillAvailable(CharacterCamera __instance)
        {
            return __instance && __instance.CameraScript;
        }

        static void TrackReturn(ref IEnumerator __result)
        {
            if (__result != null) __result = new ReturnRoutine(__result);
        }
        internal static event Action TravelStarted;
        static void NewWorldLoad(bool ___m_loadingLevel)
        {
            // Unity can abandon a coroutine without disposing its iterator.
            // A later world load must never inherit that old transition state.
            returnEpoch++;
            returnDepth = 0;
            clearingCharacters = false;
            if (!___m_loadingLevel && TravelStarted != null) TravelStarted();
        }

        // Scope follows execution, not creation of the iterator. Preserve every
        // original yield and exception, and release on completion or disposal.
        internal sealed class ReturnRoutine : IEnumerator, IDisposable
        {
            readonly IEnumerator original;
            bool entered, finished, disposed;
            int epoch;
            internal ReturnRoutine(IEnumerator original) { this.original = original; }
            public object Current { get { return original.Current; } }
            public bool MoveNext()
            {
                if (finished) return false;
                if (!entered) { entered = true; epoch = returnEpoch; returnDepth++; }
                try
                {
                    if (original.MoveNext()) return true;
                    Finish();
                    return false;
                }
                catch { Finish(); throw; }
            }
            public void Reset() { throw new NotSupportedException(); }
            void Finish()
            {
                if (finished) return;
                finished = true;
                if (entered && epoch == returnEpoch && --returnDepth == 0) clearingCharacters = false;
            }
            public void Dispose()
            {
                if (disposed) return;
                disposed = true;
                try { var disposable = original as IDisposable; if (disposable != null) disposable.Dispose(); }
                finally { Finish(); }
            }
        }

        static void BeforeClearCharacters()
        {
            if (!ReturningToMenu) return;
            clearingCharacters = true;
            reportedSquad = false;
            // ClearAllCharacters uses DestroyImmediate. Stop scene-local NPC
            // trees while all of their agents/targets still exist, rather than
            // waiting for each component's destruction-order-dependent callback.
            var departing = SceneManager.GetActiveScene();
            if (!departing.IsValid() || !departing.isLoaded || departing.name == "DontDestroyOnLoad") return;
            int stopped = 0;
            foreach (var owner in UnityEngine.Object.FindObjectsOfType<BehaviourTreeOwner>())
            {
                if (!owner || owner.gameObject.scene != departing || (!owner.isRunning && !owner.isPaused)) continue;
                try { owner.StopBehaviour(true); stopped++; }
                catch (Exception ex) { if (log != null) log.LogWarning("NPC behavior cleanup failed for " + owner.name + "; original destruction continues. " + ex); }
            }
            if (log != null && stopped > 0)
                log.LogInfo("Stopped " + stopped + " departing NPC behavior tree(s) before character cleanup in " + departing.name + ".");
        }
    }
}
