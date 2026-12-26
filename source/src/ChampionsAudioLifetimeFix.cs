using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using System.Threading;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    // Champions' selection policy is retained. Only its global object search is
    // replaced: searching all native objects from OnDestroy crashed Unity.
    internal static class ChampionsAudioLifetimeFix
    {
        static readonly List<GlobalAudioManager> managers = new List<GlobalAudioManager>();
        static int mainThread;
        static Harmony harmony;

        internal static void Install(string managed, ManualLogSource log)
        {
            if (harmony != null) return;
            Harmony installing = null;
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) return;
                var assembly = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetType("Champions_of_Elatt.NPCs.AudioManagerGuard") != null);
                if (assembly == null) return;
                string hash;
                using (var f = File.OpenRead(assembly.Location)) using (var sha = SHA256.Create())
                    hash = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                if (hash != ChampionsKnown.Hash110 && hash != ChampionsKnown.Hash110Fixed)
                    throw new InvalidOperationException("Unsupported Champions audio lifetime build.");
                var type = assembly.GetType("Champions_of_Elatt.NPCs.AudioManagerGuard", true);
                var choose = type.GetMethod("Choose", BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(GlobalAudioManager) }, null);
                var previous = type.GetField("_previous", BindingFlags.NonPublic | BindingFlags.Static);
                var awake = AccessTools.DeclaredMethod(typeof(GlobalAudioManager), "Awake");
                var destroy = AccessTools.DeclaredMethod(typeof(GlobalAudioManager), "OnDestroy");
                if (choose == null || choose.ReturnType != typeof(GlobalAudioManager) || previous == null || previous.FieldType != typeof(GlobalAudioManager) || awake == null || destroy == null)
                    throw new InvalidOperationException("Audio manager lifetime API changed.");
                mainThread = Thread.CurrentThread.ManagedThreadId;
                managers.Clear();
                // Known singleton references cover managers created before this plugin.
                Register(Global.AudioManager);
                Register(previous.GetValue(null) as GlobalAudioManager);
                installing = new Harmony("Outwardz.AetherialEndeavorsFixes.ChampionsAudioLifetime");
                installing.Patch(awake, postfix: new HarmonyMethod(typeof(ChampionsAudioLifetimeFix), "AwakePostfix") { priority = Priority.First });
                installing.Patch(destroy, prefix: new HarmonyMethod(typeof(ChampionsAudioLifetimeFix), "DestroyPrefix") { priority = Priority.First });
                installing.Patch(choose, transpiler: new HarmonyMethod(typeof(ChampionsAudioLifetimeFix), "Transpile"));
                harmony = installing;
                log.LogInfo("Champions audio lifetime fix ready: replacement managers tracked through Awake/OnDestroy; no global object search during scene teardown.");
            }
            catch (Exception ex)
            {
                if (installing != null) installing.UnpatchSelf();
                managers.Clear();
                log.LogWarning("Champions audio lifetime fix could not start; original audio handling retained. " + ex);
            }
        }

        static void Register(GlobalAudioManager manager)
        {
            if (Thread.CurrentThread.ManagedThreadId != mainThread || !manager) return;
            if (!managers.Any(x => ReferenceEquals(x, manager))) managers.Add(manager);
        }
        static void AwakePostfix(GlobalAudioManager __instance) { Register(__instance); }
        static void DestroyPrefix(GlobalAudioManager __instance)
        {
            if (Thread.CurrentThread.ManagedThreadId != mainThread) return;
            managers.RemoveAll(x => ReferenceEquals(x, __instance) || !x);
        }
        static GlobalAudioManager[] Snapshot()
        {
            // Do not call any Unity object API from a foreign worker thread.
            if (Thread.CurrentThread.ManagedThreadId != mainThread) return new GlobalAudioManager[0];
            managers.RemoveAll(x => !x);
            return managers.Where(x => x.gameObject.activeInHierarchy && (x.hideFlags & HideFlags.DontSave) == 0 &&
                (x.gameObject.hideFlags & HideFlags.DontSave) == 0)
                .OrderBy(x => x.GetInstanceID()).ToArray();
        }
        internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var replacement = typeof(ChampionsAudioLifetimeFix).GetMethod("Snapshot", BindingFlags.NonPublic | BindingFlags.Static);
            int count = 0;
            foreach (var i in code)
            {
                var m = i.operand as MethodInfo;
                if (i.opcode == OpCodes.Call && m != null && m.DeclaringType == typeof(UnityEngine.Object) &&
                    m.Name == "FindObjectsOfType" && m.IsGenericMethod && m.GetGenericArguments().SequenceEqual(new[] { typeof(GlobalAudioManager) }) && m.GetParameters().Length == 0)
                { i.operand = replacement; count++; }
            }
            if (count != 1) throw new InvalidOperationException("Expected one exact Champions audio search.");
            return code;
        }
    }
}
