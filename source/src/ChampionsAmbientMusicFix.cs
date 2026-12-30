using System;
using System.Collections;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class ChampionsAmbientMusicFix
    {
        internal static void Install(ManualLogSource log)
        {
            if (!DonorSceneFixes.Enabled) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.ChampionsAmbientMusic");
            try
            {
                var start = AccessTools.DeclaredMethod(typeof(GlobalAudioManager), "StartAmbient", Type.EmptyTypes);
                harmony.Patch(start, postfix: new HarmonyMethod(typeof(ChampionsAmbientMusicFix), "CheckMusicOwner"));
                log.LogInfo("Champions ambient music ownership fix ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Champions ambient music ownership fix could not start. " + error);
            }
        }

        private static void CheckMusicOwner(GlobalAudioManager __instance, ref IEnumerator __result)
        {
            __result = PlayWhileOwned(__instance, __result);
        }

        private static IEnumerator PlayWhileOwned(GlobalAudioManager manager, IEnumerator playback)
        {
            // The native coroutine runs on Global and can outlive its scene's audio manager.
            // Check ownership again after its delay, before it can change the shared music queue.
            try
            {
                while (manager && ReferenceEquals(Global.AudioManager, manager) && playback.MoveNext())
                    yield return playback.Current;
            }
            finally
            {
                var disposable = playback as IDisposable;
                if (disposable != null) disposable.Dispose();
            }
        }
    }
}
