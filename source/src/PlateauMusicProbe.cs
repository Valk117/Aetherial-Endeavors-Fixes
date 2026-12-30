using System;
using System.Globalization;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Music = GlobalAudioManager.Sounds;

namespace AetherialEndeavorsFixes
{
    // Main-thread timing only. Never record sound or change global audio settings.
    internal static class PlateauMusicProbe
    {
        static ManualLogSource log;
        static string previous, route, start;
        static int outward, inward, starts;
        static float loaded, played, lastFrame, longestFrame;
        static double loadedDsp, playedDsp;
        static AudioSource source;
        static bool firstCrossing, softened;

        internal static void Install(Harmony h, ManualLogSource logger = null)
        {
            try
            {
                h.Patch(AccessTools.DeclaredMethod(typeof(GlobalAudioManager), "PlayMusic",
                    new[] { typeof(Music), typeof(float) }),
                    prefix: new HarmonyMethod(typeof(PlateauMusicProbe), "BeforePlay"),
                    postfix: new HarmonyMethod(typeof(PlateauMusicProbe), "AfterPlay"));
                h.Patch(AccessTools.DeclaredMethod(typeof(GlobalAudioManager), "FadeMusic",
                    new[] { typeof(Music), typeof(bool), typeof(float) }),
                    prefix: new HarmonyMethod(typeof(PlateauMusicProbe), "StartFade"));
                log = logger;
                SceneManager.sceneLoaded += Loaded;
            }
            catch (Exception ex)
            {
                if (logger != null) logger.LogWarning("Plateau music diagnostics unavailable: " + ex.Message);
            }
        }

        static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            Reset();
            string next = scene.name;
            if (next == "LowMemory_TransitionScene") return;
            string from = previous;
            previous = next;
            bool toField = from == "Harmattan" && next == "AntiqueField";
            if (!toField && !(from == "AntiqueField" && next == "Harmattan")) return;
            try
            {
                loaded = Time.realtimeSinceStartup;
                loadedDsp = AudioSettings.dspTime;
                var current = AccessTools.Field(typeof(GlobalAudioManager), "s_currentMusic");
                firstCrossing = (toField ? outward : inward) == 0;
                route = "Plateau music: " + from + " -> " + next + " #" + (toField ? ++outward : ++inward)
                    + ", music at scene load=" + (current == null ? "unknown" : current.GetValue(null));
            }
            catch (Exception) { Reset(); }
        }

        static void BeforePlay(out float __state)
        {
            __state = route == null ? 0f : Time.realtimeSinceStartup;
        }

        static bool Destination(Music track)
        {
            return previous == "Harmattan"
                ? track == Music.BGM_TownHarmattan || track == Music.BGM_TownHarmattanNIGHT
                : track == Music.BGM_RegionAntiqueFields || track == Music.BGM_RegionAntiquePlateau
                    || track == Music.BGM_RegionAntiquePlateauNIGHT;
        }

        // The game creates a new source at full volume, calls Play, then applies
        // its fade. Seed only a silent, fresh source and let the original coroutine
        // ramp to the captured OrigVolume. Respect other mods' nonzero fades.
        static void StartFade(GlobalAudioManager __instance, Music __0, bool __1, ref float __2,
            DictionaryExt<Music,GlobalAudioManager.MusicSource> ___s_musicSources)
        {
            if (!__1 || __2 != 0f || route == null || !firstCrossing || starts != 0 || softened ||
                !Destination(__0) || !ReferenceEquals(__instance, Global.AudioManager)) return;
            GlobalAudioManager.MusicSource item;
            if (___s_musicSources == null || !___s_musicSources.TryGetValue(__0, out item) || item == null ||
                !item.Source || !item.Source.clip || item.Source.isPlaying || item.OrigVolume <= 0f ||
                item.Source.timeSamples != 0 || item.SceneName != previous) return;
            item.Source.volume = 0f;
            __2 = 0.25f;
            softened = true;
        }

        static void AfterPlay(GlobalAudioManager __instance, Music __0, float __1, AudioSource __result, float __state)
        {
            if (route == null) return;
            try
            {
                if (!ReferenceEquals(__instance, Global.AudioManager)) return;
                if (!Destination(__0)) return;
                if (++starts > 1) return;
                source = __result;
                played = lastFrame = Time.realtimeSinceStartup;
                playedDsp = AudioSettings.dspTime;
                longestFrame = 0f;
                int length, buffers;
                AudioSettings.GetDSPBufferSize(out length, out buffers);
                start = string.Format(CultureInfo.InvariantCulture,
                    ", track={0}, fade={1:F2}s, scene to play wall/DSP={2:F3}/{3:F3}s, PlayMusic={4:F1}ms, "
                    + "output={5}Hz, DSP buffers={6}x{7}, start [{8}]",
                    __0, softened ? 0.25f : __1, played - loaded, playedDsp - loadedDsp, (played - __state) * 1000f,
                    AudioSettings.outputSampleRate, buffers, length, State());
            }
            catch (Exception) { Reset(); }
        }

        static string State()
        {
            if (!source) return "no source";
            var clip = source.clip;
            if (!clip) return "no clip";
            return clip.name + ", " + clip.loadType + ", " + clip.loadState + ", " + clip.frequency
                + "Hz, playing=" + source.isPlaying + ", volume=" + source.volume.ToString("F3", CultureInfo.InvariantCulture)
                + ", sample=" + source.timeSamples;
        }

        internal static void Tick()
        {
            if (route == null) return;
            try
            {
                float now = Time.realtimeSinceStartup;
                if (starts == 0)
                {
                    if (now - loaded < 90f) return;
                    Report(route + ", no destination ambient PlayMusic observed within 90s.");
                    return;
                }
                longestFrame = Mathf.Max(longestFrame, now - lastFrame);
                lastFrame = now;
                if (now - played < 5f) return;
                Report(route + start + string.Format(CultureInfo.InvariantCulture,
                    ", after wall/DSP={0:F3}/{1:F3}s [{2}], ambient starts={3}, longest update gap={4:F1}ms.",
                    now - played, AudioSettings.dspTime - playedDsp, State(), starts, longestFrame * 1000f));
            }
            catch (Exception) { Reset(); }
        }

        static void Report(string line)
        {
            Reset();
            if (log != null) log.LogInfo(line);
            else Debug.Log(line);
        }

        static void Reset()
        {
            route = start = null;
            source = null;
            starts = 0;
            firstCrossing = softened = false;
        }
    }
}
