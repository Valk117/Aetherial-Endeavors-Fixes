using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;
using NodeCanvas.StateMachines;
using NodeCanvas.Tasks.Actions;

namespace AetherialEndeavorsFixes
{
    // Only the quest instances read from the local character save can be candidates.
    // Entering the Plateau normally resumes suspended quests, without this sync.
    internal static class PlateauQuestRestore
    {
        sealed class Saved
        {
            internal HashSet<UID> stamps;
            internal bool finished;
        }
        static readonly Dictionary<QuestProgress, Saved> pending = new Dictionary<QuestProgress, Saved>();
        static FieldInfo fromSave;
        static int handle, prevented, completions;
        [ThreadStatic] static QuestProgress enabling;
        [ThreadStatic] static QuestProgress replay;
        [ThreadStatic] static QuestProgress finishing;

        static HarmonyMethod Hook(string name) { return new HarmonyMethod(typeof(PlateauQuestRestore), name); }
        internal static void Install(ManualLogSource log)
        {
            var h = new Harmony("Outwardz.AetherialEndeavorsFixes.PlateauQuestRestore");
            try
            {
                fromSave = AccessTools.Field(typeof(NetworkLevelLoader), "m_loadingLevelFromSave");
                if (fromSave == null || fromSave.FieldType != typeof(bool)) throw new MissingFieldException("save flag");
                var q = typeof(QuestProgress);
                h.Patch(AccessTools.Method(q, "OnReceiveNetworkSync", new[] {typeof(string[])}), postfix: Hook("Synced"));
                h.Patch(AccessTools.Method(q, "EnableQuest"), prefix: Hook("Enter"), finalizer: Hook("Leave"));
                h.Patch(AccessTools.DeclaredMethod(typeof(QuestAction_AddLogEntry), "OnExecute"),
                    prefix: Hook("Entry"), finalizer: Hook("EndEntry"));
                h.Patch(AccessTools.Method(q, "RequestNotificationUpdate"), prefix: Hook("Queue"), finalizer: Hook("EndQueue"));
                h.Patch(AccessTools.Method(q, "SetIsCompleted"), prefix: Hook("Finish"), finalizer: Hook("EndFinish"));
                h.Patch(AccessTools.Method(q, "ShowNotification"), prefix: Hook("AllowNotice"));
                SceneManager.sceneUnloaded += Unloaded;
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch { }
                log.LogWarning("Plateau journal restore checks unavailable: " + e.Message);
            }
        }

        internal static void Begin(int scene)
        {
            handle = scene;
            pending.Clear();
            prevented = completions = 0;
        }

        static void Unloaded(Scene scene) { if (handle == scene.handle) Begin(0); }

        internal static string Summary()
        {
            var result = " Restored journal requests skipped=" + prevented + ", old completions skipped=" + completions + ".";
            Begin(0);
            return result;
        }

        static void Synced(QuestProgress __instance, DictionaryExt<UID,float> ___m_timedLogEntries)
        {
            if (handle == 0 || !PhotonNetwork.offlineMode || PhotonNetwork.isNonMasterClientInRoom) return;
            var l = NetworkLevelLoader.Instance;
            if (!l || l.IsOverallLoadingDone || !(bool)fromSave.GetValue(l) ||
                SceneManager.GetActiveScene().handle != handle || pending.ContainsKey(__instance)) return;
            pending.Add(__instance, new Saved {
                stamps = ___m_timedLogEntries == null ? new HashSet<UID>() : new HashSet<UID>(___m_timedLogEntries.Keys)
            });
        }

        static void Enter(QuestProgress __instance, QuestProgress.ProgressState ___m_progressState, out QuestProgress __state)
        {
            __state = enabling;
            enabling = null;
            Saved saved;
            if (!pending.TryGetValue(__instance, out saved)) return;
            if (___m_progressState != QuestProgress.ProgressState.Pending || !PhotonNetwork.offlineMode)
            {
                pending.Remove(__instance);
                return;
            }
            var q = __instance.Item as Quest;
            saved.finished = q && q.CompletionGameTime > 0f;
            enabling = __instance;
        }
        static void Leave(QuestProgress __instance, QuestProgress __state)
        {
            enabling = __state;
            Saved saved;
            if (pending.TryGetValue(__instance, out saved) && !saved.finished) pending.Remove(__instance);
        }

        // Untimed opening rows have no timestamp. Some quests pass through
        // branch/setup states before their opening entry. Match only the first
        // row built synchronously by the restored quest's own initial activation.
        static void Entry(QuestAction_AddLogEntry __instance, out QuestProgress __state)
        {
            __state = replay;
            replay = null;
            if (pending.Count == 0 || !PhotonNetwork.offlineMode) return;
            var tree = __instance.ownerSystem as QuestTree;
            var q = tree == null ? null : __instance.agent;
            Saved saved;
            if (!q || !pending.TryGetValue(q, out saved)) return;
            if (ReferenceEquals(enabling, q) &&
                (__instance.DisplayTimeReceived
                    ? !__instance.LogUID.IsNull && saved.stamps.Contains(__instance.LogUID) && !__instance.IsCompleted
                    : q.LogEntries.Count == 0 && tree.currentState != null
                        && !__instance.IsCompleted))
                replay = q;
        }
        static void EndEntry(QuestProgress __state) { replay = __state; }

        // Use the vanilla coalescing branch during this call only. The original
        // still marks the item changed and refreshes the journal. Never cancel
        // an existing Invoke or clear an update from another action.
        static void Queue(QuestProgress __instance, ref bool ___m_notificationPending, out bool __state)
        {
            __state = false;
            if (___m_notificationPending || pending.Count == 0 || !PhotonNetwork.offlineMode) return;
            Saved saved;
            if (!ReferenceEquals(replay, __instance) &&
                (!pending.TryGetValue(__instance, out saved) || !saved.finished)) return;
            var loader = NetworkLevelLoader.Instance;
            if (!loader || (!loader.IsOverallLoadingDone && loader.IsJoiningWorld)) return;
            __state = true;
            ___m_notificationPending = true;
            prevented++;
        }
        static void EndQueue(ref bool ___m_notificationPending, bool __state)
        {
            if (__state) ___m_notificationPending = false;
        }
        static void Finish(QuestProgress __instance, out QuestProgress __state)
        {
            __state = finishing;
            Saved saved;
            finishing = pending.TryGetValue(__instance, out saved) && saved.finished && PhotonNetwork.offlineMode
                ? __instance : null;
        }
        static bool AllowNotice(QuestProgress __instance)
        {
            if (!ReferenceEquals(finishing, __instance)) return true;
            completions++;
            return false;
        }
        static void EndFinish(QuestProgress __instance, QuestProgress __state)
        {
            finishing = __state;
            if (__instance && __instance.IsCompleted) pending.Remove(__instance);
        }
    }
}
