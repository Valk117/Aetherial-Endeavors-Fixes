using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace AetherialEndeavorsFixes
{
    internal static class AudioTransitionDiagnostics
    {
        internal const string MissingManager = "[Audio] The manager in Global.AudioManager is being destroyed and no other living one exists. Sound will fail until a scene brings one.";
        const string MissingLiveManagerStart = "[Audio] Global.AudioManager is dead (";
        const string MissingLiveManagerEnd = ") and NO living GlobalAudioManager exists to replace it. Every sound in the game will fail until a scene brings one.";
        const string MissingSweepManager = "[Audio] No audio manager could be found before the sweep - nothing pinned. Global.AudioManager was null and no GlobalAudioManager is loaded.";
        internal static bool Quitting;
        internal static bool ExpectedTeardown(bool quitting, bool loaderExists, bool inLoading)
        { return quitting || (loaderExists && inLoading); }

        internal static void Install(string managed, ManualLogSource logger)
        {
            Harmony harmony = null;
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) return;
                var assembly = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetType("Champions_of_Elatt.NPCs.AudioManagerGuard/OnDestroyPatch".Replace('/', '+')) != null);
                if (assembly == null) return;
                string hash;
                using (var stream = File.OpenRead(assembly.Location)) using (var sha = SHA256.Create())
                    hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                if (hash != ChampionsKnown.Hash110Fixed && hash != ChampionsKnown.Hash110)
                    throw new InvalidOperationException("Unsupported Champions audio diagnostic build.");
                var type = assembly.GetType("Champions_of_Elatt.NPCs.AudioManagerGuard+OnDestroyPatch", true);
                var prefix = type.GetMethod("Prefix", BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(GlobalAudioManager) }, null);
                var live = assembly.GetType("Champions_of_Elatt.NPCs.AudioManagerGuard", true).GetMethod("Live", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, Type.EmptyTypes, null);
                var pin = assembly.GetType("Champions_of_Elatt.NPCs.AudioPoolRepair", true).GetMethod("PinLoadedSounds", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, Type.EmptyTypes, null);
                if (prefix == null || prefix.ReturnType != typeof(void) || live == null || live.ReturnType != typeof(GlobalAudioManager) || pin == null || pin.ReturnType != typeof(void))
                    throw new InvalidOperationException("Champions audio diagnostic API differs from the tested build.");
                harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.AudioTransitionDiagnostics");
                harmony.Patch(prefix, transpiler: new HarmonyMethod(typeof(AudioTransitionDiagnostics), "Transpile"));
                harmony.Patch(live, transpiler: new HarmonyMethod(typeof(AudioTransitionDiagnostics), "TranspileLive"));
                harmony.Patch(pin, transpiler: new HarmonyMethod(typeof(AudioTransitionDiagnostics), "TranspilePin"));
                logger.LogInfo("Champions audio diagnostics ready for scene teardown and the low-memory loading scene; unexpected manager loss remains an error.");
            }
            catch (Exception ex)
            {
                if (harmony != null)
                    try { harmony.UnpatchSelf(); }
                    catch (Exception cleanup) { logger.LogWarning("Audio diagnostic hook cleanup failed: " + cleanup); }
                logger.LogWarning("Audio teardown diagnostic correction could not start; original diagnostics retained. " + ex);
            }
        }
        static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceDiagnostic(instructions, "LogError", "Report", MissingManager);
        }
        static IEnumerable<CodeInstruction> TranspilePin(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceDiagnostic(instructions, "LogWarning", "ReportSweep", MissingSweepManager);
        }
        static IEnumerable<CodeInstruction> TranspileLive(IEnumerable<CodeInstruction> instructions)
        {
            return ReplaceDiagnostic(instructions, "LogError", "ReportLive", MissingLiveManagerEnd, MissingLiveManagerStart);
        }
        static IEnumerable<CodeInstruction> ReplaceDiagnostic(IEnumerable<CodeInstruction> instructions, string originalMethod, string replacementMethod, string message, string prefix = null)
        {
            var code = instructions.ToList();
            var original = typeof(ManualLogSource).GetMethod(originalMethod, new[] { typeof(object) });
            var replacement = typeof(AudioTransitionDiagnostics).GetMethod(replacementMethod, BindingFlags.Static | BindingFlags.NonPublic);
            int changed = 0;
            for (int i = 1; i < code.Count; i++)
            {
                if (!code[i].Calls(original)) continue;
                if (prefix == null)
                {
                    if (code[i - 1].opcode != OpCodes.Ldstr || !Equals(code[i - 1].operand, message)) continue;
                }
                else
                {
                    if (i < 5 || code[i - 5].opcode != OpCodes.Ldstr || !Equals(code[i - 5].operand, prefix) ||
                        code[i - 2].opcode != OpCodes.Ldstr || !Equals(code[i - 2].operand, message) ||
                        !code[i - 1].Calls(typeof(string).GetMethod("Concat", new[] { typeof(string), typeof(string), typeof(string) }))) continue;
                }
                code[i].opcode = OpCodes.Call;
                code[i].operand = replacement;
                changed++;
            }
            if (changed != 1) throw new InvalidOperationException("Expected exactly one supported missing-manager diagnostic.");
            return code;
        }
        static bool IsLowMemoryLoading()
        {
            try
            {
                var loader = NetworkLevelLoader.Instance;
                return loader && loader.InLoading && !Global.AudioManager && SceneManager.GetActiveScene().name == "LowMemory_TransitionScene";
            }
            catch { return false; }
        }
        static void ReportLive(ManualLogSource logger, object message)
        {
            if (IsLowMemoryLoading()) logger.LogInfo("[Audio] The low-memory loading scene has no audio manager. The destination scene supplies its own.");
            else logger.LogError(message);
        }
        static void ReportSweep(ManualLogSource logger, object message)
        {
            if (IsLowMemoryLoading()) logger.LogInfo("[Audio] There are no scene audio clips to retain during the low-memory loading sweep.");
            else logger.LogWarning(message);
        }
        static void Report(ManualLogSource logger, object message)
        {
            bool expected = Quitting;
            try
            {
                var loader = NetworkLevelLoader.Instance;
                expected = ExpectedTeardown(Quitting || SceneExitFix.ReturningToMenu, loader, loader && loader.InLoading);
            }
            catch { /* Keep the original severity if loading state is unavailable. */ }
            if (expected) logger.LogInfo("[Audio] Audio manager released during loading or application exit; the next scene supplies its own manager.");
            else logger.LogError(message);
        }
    }
}
