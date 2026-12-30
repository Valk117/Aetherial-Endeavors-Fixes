using System;
using System.Collections;
using System.Globalization;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AetherialEndeavorsFixes
{
    // Local counts only. Never change quest, UI, sound or loading state.
    internal static class PlateauArrivalDiagnostics
    {
        static RuntimePlugin plugin;
        static ManualLogSource log;
        static int generation, sceneHandle;
        static bool collecting;
        static int sync, lateSync, questNotices, bufferedCalls;

        internal static void Install(RuntimePlugin owner, string managed, ManualLogSource logger)
        {
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.PlateauArrival");
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) return;
                harmony.Patch(AccessTools.Method(typeof(QuestProgress), "OnReceiveNetworkSync", new[] { typeof(string[]) }),
                    prefix: new HarmonyMethod(typeof(PlateauArrivalDiagnostics), "Sync"));
                harmony.Patch(AccessTools.Method(typeof(QuestProgress), "ShowNotification"),
                    prefix: new HarmonyMethod(typeof(PlateauArrivalDiagnostics), "QuestNotice"));
                harmony.Patch(AccessTools.Method(typeof(NotificationDisplay), "ShowNotificationBuffered"),
                    prefix: new HarmonyMethod(typeof(PlateauArrivalDiagnostics), "Buffered"));
                plugin = owner;
                log = logger;
                SceneManager.sceneLoaded += Loaded;
                SceneManager.sceneUnloaded += Unloaded;
                PlateauMusicProbe.Install(harmony, logger);
                PlateauQuestRestore.Install(logger);
            }
            catch (Exception e)
            {
                try { harmony.UnpatchSelf(); } catch { }
                logger.LogWarning("Plateau diagnostics unavailable: " + e.Message);
            }
        }

        static void Sync()
        {
            if (!collecting) return;
            sync++;
            var loader = NetworkLevelLoader.Instance;
            if (loader && loader.IsOverallLoadingDone) lateSync++;
        }
        static void QuestNotice() { if (collecting) questNotices++; }
        static void Buffered() { if (collecting) bufferedCalls++; }

        static void Unloaded(Scene scene)
        {
            if (collecting && scene.handle == sceneHandle) collecting = false;
        }
        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (!plugin || scene.name != "AntiqueField" || mode == LoadSceneMode.Additive) return;
            sceneHandle = scene.handle;
            PlateauQuestRestore.Begin(scene.handle);
            sync = lateSync = questNotices = bufferedCalls = 0;
            collecting = true;
            plugin.StartCoroutine(Sample(++generation));
        }
        static IEnumerator Sample(int visit)
        {
            float deadline = Time.realtimeSinceStartup + 120f;
            float last = -1f, seconds = 0f, worst = 0f;
            int frames = 0, slow = 0, unfocused = 0;
            while (collecting && generation == visit)
            {
                yield return null;
                if (!collecting || generation != visit) yield break;
                float now = Time.realtimeSinceStartup;
                var loader = NetworkLevelLoader.Instance;
                if (now >= deadline) break;
                if (!loader || !loader.IsOverallLoadingDone || loader.IsGameplayLoading ||
                    !loader.ContinueAfterLoading || loader.IsGameplayPaused)
                {
                    last = -1f;
                    continue;
                }
                if (last >= 0f)
                {
                    float dt = now - last;
                    seconds += dt;
                    frames++;
                    if (!Application.isFocused) unfocused++;
                    if (dt > 0.05f) slow++;
                    worst = Mathf.Max(worst, dt);
                    if (seconds >= 20f) break;
                }
                last = now;
            }
            if (generation != visit || !collecting) yield break;
            collecting = false;
            log.LogInfo(string.Format(CultureInfo.InvariantCulture,
                "Plateau arrival: quest syncs={0}, after loading={1}, quest update/completion calls={2}, all buffered UI calls={3}. " +
                "Unpaused play: {4:F1}s, frames={5}, FPS={6:F1}, over 50ms={7}, worst={8:F1}ms, unfocused frames={9}.",
                sync, lateSync, questNotices, bufferedCalls, seconds, frames,
                seconds > 0 ? frames / seconds : 0f, slow, worst * 1000f, unfocused) + PlateauQuestRestore.Summary());
        }
    }
}
