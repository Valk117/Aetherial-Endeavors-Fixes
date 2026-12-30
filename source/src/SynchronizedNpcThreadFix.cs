using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using System.Threading.Tasks;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AetherialEndeavorsFixes
{
    internal static class SynchronizedNpcThreadFix
    {
        internal const string HashA = "dd291a4a9b278e62d0a14cb3580398dff1ded9801da71ab8cdf5658cd8ca5a76";
        internal const string HashB = "278f61aad54301b4e471f2f78b9f3c7354baf489863941092b599199aca4bbd3";
        static readonly Dictionary<int, int> generations = new Dictionary<int, int>();
        static int nextGeneration;
        static NpcContinuationDispatcher dispatcher;
        static Harmony harmony;
        static int lastSceneHandle;
        static int lastSceneFrame = -1;

        internal static void Install(string managed, ManualLogSource log)
        {
            if (dispatcher != null) return;
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed))
                    throw new InvalidOperationException("Unsupported game build.");
                var assembly = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SynchronizedWorldObjects");
                if (assembly == null) { log.LogInfo("Synchronized NPC thread fix inactive: NPC helper is not loaded."); return; }
                string hash = RuntimeFiles.Identity(assembly);
                if (hash != HashA && hash != HashB) throw new InvalidOperationException("Unsupported NPC helper file: " + hash);
                var context = SynchronizationContext.Current;
                if (context == null || context.GetType().FullName != "UnityEngine.UnitySynchronizationContext")
                    throw new InvalidOperationException("Unity main-thread synchronization context is unavailable.");
                var type = assembly.GetType("SynchronizedWorldObjects.SynchronizedNPC", true);
                var methods = new[] {
                    type.GetMethod("SetupClientSide", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null,
                        new[] { typeof(int), typeof(string), typeof(int), typeof(int), typeof(string) }, null),
                    type.GetMethod("SetupServerSide", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null),
                    type.GetMethod("AITick", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null)
                };
                if (methods.Any(m => m == null) || methods[0].ReturnType != typeof(object) || methods[1].ReturnType != typeof(object) || methods[2].ReturnType != typeof(void))
                    throw new InvalidOperationException("NPC continuation methods differ from the tested helper.");
                dispatcher = new NpcContinuationDispatcher(TaskScheduler.FromCurrentSynchronizationContext(), CaptureSceneLifetime,
                    ex => log.LogError("Synchronized NPC callback failed on the main thread: " + ex));
                harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.NpcMainThread");
                var transpiler = new HarmonyMethod(typeof(SynchronizedNpcThreadFix).GetMethod("Transpile", BindingFlags.NonPublic | BindingFlags.Static));
                foreach (var method in methods) harmony.Patch(method, transpiler: transpiler);
                var manager = assembly.GetType("SynchronizedWorldObjects.SynchronizedWorldObjectManager", true);
                var sceneLoaded = AccessTools.DeclaredMethod(manager, "OnSceneLoaded", Type.EmptyTypes);
                if (sceneLoaded != null && sceneLoaded.IsStatic && sceneLoaded.ReturnType == typeof(void))
                {
                    harmony.Patch(sceneLoaded, prefix: new HarmonyMethod(typeof(SynchronizedNpcThreadFix), "FirstSceneNotification"));
                    log.LogInfo("Synchronized NPC spawn repair ready: process repeated scene notifications once per frame.");
                }
                SceneManager.sceneUnloaded += SceneUnloaded;
                log.LogInfo("Synchronized NPC main-thread fix ready: client retries, server setup and animation ticks; callbacks expire when their scene unloads.");
            }
            catch (Exception ex)
            {
                if (harmony != null) harmony.UnpatchSelf();
                dispatcher = null;
                log.LogWarning("Synchronized NPC thread fix could not start; other fixes remain active. " + ex);
            }
        }

        static bool FirstSceneNotification()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return true;

            // The helpers look for the finished NPC before spawning. Several synchronous
            // notifications can arrive before its network character has registered.
            int frame = Time.frameCount;
            if (frame == lastSceneFrame && scene.handle == lastSceneHandle) return false;
            lastSceneHandle = scene.handle;
            lastSceneFrame = frame;
            return true;
        }

        static int Generation(int handle) { int value; return generations.TryGetValue(handle, out value) ? value : 0; }
        static void SceneUnloaded(Scene scene) { generations.Remove(scene.handle); }
        static Func<bool> CaptureSceneLifetime()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return () => false;
            int handle = scene.handle, generation = Generation(handle);
            // Keep entries only for scenes with scheduled callbacks. A recycled
            // handle must receive a fresh token before accepting callbacks again.
            if (generation == 0)
            {
                do { nextGeneration = unchecked(nextGeneration + 1); } while (nextGeneration == 0);
                generations[handle] = generation = nextGeneration;
            }
            return () => Generation(handle) == generation && scene.isLoaded;
        }

        static Task<object> ContinueSetup(Task task, Func<Task, object> callback) { return dispatcher.Continue(task, callback); }
        static Task ContinueAnimation(Task task, Action<Task> callback) { return dispatcher.Continue(task, callback); }

        internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var calls = code.Where(i => i.opcode == OpCodes.Callvirt && i.operand is MethodInfo &&
                ((MethodInfo)i.operand).DeclaringType == typeof(Task) && ((MethodInfo)i.operand).Name == "ContinueWith").ToArray();
            var reads = code.Where(i => i.opcode == OpCodes.Call && Equals(i.operand, typeof(Console).GetMethod("Read", Type.EmptyTypes))).ToArray();
            if (calls.Length != 1 || reads.Length != 1)
                throw new InvalidOperationException("Expected one NPC continuation and one unused console read.");
            var method = (MethodInfo)calls[0].operand;
            MethodInfo replacement;
            if (method.IsGenericMethod && method.GetGenericArguments().SequenceEqual(new[] { typeof(object) }) &&
                method.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(Func<Task, object>) }))
                replacement = typeof(SynchronizedNpcThreadFix).GetMethod("ContinueSetup", BindingFlags.NonPublic | BindingFlags.Static);
            else if (!method.IsGenericMethod && method.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(Action<Task>) }))
                replacement = typeof(SynchronizedNpcThreadFix).GetMethod("ContinueAnimation", BindingFlags.NonPublic | BindingFlags.Static);
            else throw new InvalidOperationException("Unsupported NPC continuation signature.");
            int read = code.IndexOf(reads[0]);
            if (read + 1 >= code.Count || code[read + 1].opcode != OpCodes.Pop)
                throw new InvalidOperationException("Console read result unexpectedly used.");
            calls[0].opcode = OpCodes.Call; calls[0].operand = replacement;
            // Retain labels and exception blocks on both instructions.
            code[read].opcode = OpCodes.Nop; code[read].operand = null;
            code[read + 1].opcode = OpCodes.Nop; code[read + 1].operand = null;
            return code;
        }
    }
}
