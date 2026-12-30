using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class JoinSynchronizationFix
    {
        static ManualLogSource log;
        static int attempt;
        static float started;
        internal static void Install(string managed, ManualLogSource logger)
        {
            Harmony harmony = null;
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) { logger.LogWarning("Join synchronization guard inactive: unsupported game build."); return; }
                var type = typeof(NetworkLevelLoader).GetNestedType("<ConnectionCoroutine>d__87", BindingFlags.NonPublic);
                var move = type == null ? null : type.GetMethod("MoveNext", BindingFlags.Instance | BindingFlags.NonPublic);
                var request = typeof(NetworkInstantiateManager).GetMethod("RequestInstantiationData", Type.EmptyTypes);
                var receive = typeof(NetworkInstantiateManager).GetMethod("SendInstantiationData", BindingFlags.NonPublic | BindingFlags.Instance);
                var host = typeof(NetworkInstantiateManager).GetMethod("SendNewPlayerHasConnected", BindingFlags.NonPublic | BindingFlags.Instance);
                if (move == null || move.ReturnType != typeof(bool) || request == null || receive == null || host == null)
                    throw new InvalidOperationException("Join synchronization methods differ from the tested build.");
                log = logger;
                harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.JoinSynchronization");
                harmony.Patch(move, transpiler: Hook("Transpile"));
                harmony.Patch(request, prefix: Hook("Request"), finalizer: Hook("RequestFinished"));
                harmony.Patch(host, prefix: Hook("HostRequest"), finalizer: Hook("HostFinished"));
                harmony.Patch(receive, prefix: Hook("Receiving"), finalizer: Hook("Received"));
                logger.LogInfo("Join synchronization guard ready: the native 30-second data timeout uses real time; request/host/reply failures remain visible.");
            }
            catch (Exception ex)
            {
                if (harmony != null) harmony.UnpatchSelf();
                logger.LogWarning("Join synchronization guard could not start; original protocol retained. " + ex);
            }
        }
        static HarmonyMethod Hook(string name) { return new HarmonyMethod(typeof(JoinSynchronizationFix).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)); }
        static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var clock = typeof(Time).GetProperty("time").GetGetMethod();
            var real = typeof(Time).GetProperty("realtimeSinceStartup").GetGetMethod();
            var sites = new List<int>();
            for (int i = 0; i < code.Count; i++)
            {
                if (!code[i].Calls(clock)) continue;
                // Replace only the request timestamp and its timeout subtraction.
                // All loading waits, gameplay clocks and the native failure path remain intact.
                var store = i + 1 < code.Count ? code[i + 1].operand as FieldInfo : null;
                var read = i + 2 < code.Count ? code[i + 2].operand as FieldInfo : null;
                if (store != null && store.Name == "<requestTime>5__4" && code[i + 1].opcode == OpCodes.Stfld ||
                    read != null && read.Name == "<requestTime>5__4" && code[i + 2].opcode == OpCodes.Ldfld &&
                    i + 4 < code.Count && code[i + 3].opcode == OpCodes.Sub && code[i + 4].opcode == OpCodes.Ldc_R4 && Equals(code[i + 4].operand, 30f))
                    sites.Add(i);
            }
            if (real == null || sites.Count != 2) throw new InvalidOperationException("Native join timeout clock sites differ from the tested build.");
            foreach (int i in sites) code[i].operand = real;
            return code;
        }
        static string Context()
        {
            var player = PhotonNetwork.player; var master = PhotonNetwork.masterClient;
            var loader = NetworkLevelLoader.Instance;
            var manager = NetworkInstantiateManager.Instance;
            return "role=" + (PhotonNetwork.isMasterClient ? "host" : "guest") + ", inRoom=" + PhotonNetwork.inRoom +
                ", local=" + (player == null ? -1 : player.ID) + ", master=" + (master == null ? -1 : master.ID) +
                ", players=" + PhotonNetwork.playerList.Length + ", view=" + (manager && manager.photonView ? manager.photonView.viewID : -1) +
                ", scene=" + SceneManagerHelper.ActiveSceneName + ", loading=" + (loader && loader.IsGameplayLoading) + ", timeScale=" + Time.timeScale;
        }
        static void Report(string text, Exception error)
        {
            // Diagnostics must never interrupt a successful native request/reply.
            try { if (log != null) { if (error == null) log.LogInfo(text + "; " + Context()); else log.LogError(text + "; " + Context() + "; " + error); } }
            catch { }
        }
        static void Request() { attempt++; started = Time.realtimeSinceStartup; Report("World sync request " + attempt, null); }
        static Exception RequestFinished(Exception __exception) { if (__exception != null) Report("World sync request threw", __exception); return __exception; }
        static void HostRequest(PhotonMessageInfo __1) { Report("World sync host received request from " + (__1.sender == null ? -1 : __1.sender.ID), null); }
        static Exception HostFinished(Exception __exception) { Report(__exception == null ? "World sync host request handler completed" : "World sync host request handler failed", __exception); return __exception; }
        static void Receiving(string __0, string __2, string __3, string __4)
        {
            Report("World sync reply received for scene=" + __0 + ", payload characters=" + Length(__2) + "/" + Length(__3) + "/" + Length(__4), null);
        }
        static int Length(string value) { return value == null ? 0 : value.Length; }
        static Exception Received(NetworkInstantiateManager __instance, Exception __exception)
        {
            Report(__exception == null ? "World sync reply handler completed; dataReceived=" + (__instance && __instance.InstantiationDataReceived) +
                ", elapsed=" + (Time.realtimeSinceStartup - started).ToString("F2") + " real seconds" : "World sync reply application failed", __exception);
            return __exception;
        }
    }
}
