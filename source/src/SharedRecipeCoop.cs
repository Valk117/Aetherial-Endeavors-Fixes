using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class SharedRecipeCoop
    {
        internal const string PluginId = "bluedom.sharedrecipes";
        private const byte EventCode = 182;
        private const string Protocol = "Outwardz.SharedRecipes/1";
        private const byte Learned = 1, RequestHost = 2, HostRecipes = 3, HostComplete = 4;
        private const int BatchSize = 64, MaxQueuedRecipes = 8192;

        private static readonly HashSet<string> pending = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<int> waitingGuests = new HashSet<int>();
        private static MonoBehaviour runner;
        private static ManualLogSource log;
        private static FieldInfo ownerField, loadedField, definitionsField;
        private static Room room;
        private static int hostId;
        private static bool hostComplete, applying, pumping;
        private static float nextHostRequest;

        internal static void Install(MonoBehaviour component, ManualLogSource logger)
        {
            BepInEx.PluginInfo plugin;
            if (!Chainloader.PluginInfos.TryGetValue(PluginId, out plugin) || !plugin.Instance) return;
            var donor = plugin.Instance.GetType();
            if (donor.FullName != "SharedRecipes.Plugin" || donor.Assembly.GetName().Name != "SharedRecipes") return;
            var hooks = donor.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)
                .Where(type => type.Name == "NetworkLEvelLoader_UnPauseGameplay" || type.Name == "CharacterRecipeKnowledge_LearnRecipe").ToArray();
            if (hooks.Length != 2 || hooks.Any(type => type.IsDefined(typeof(HarmonyPatch), false))) return;

            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.SharedRecipes");
            try
            {
                runner = component;
                log = logger;
                ownerField = AccessTools.DeclaredField(typeof(CharacterKnowledge), "m_character");
                loadedField = AccessTools.DeclaredField(typeof(CharacterRecipeKnowledge), "m_recipeLoaded");
                definitionsField = AccessTools.DeclaredField(typeof(RecipeManager), "m_recipes");
                if (ownerField == null || loadedField == null || definitionsField == null) throw new MissingFieldException("Recipe knowledge fields");

                var learn = AccessTools.DeclaredMethod(typeof(CharacterRecipeKnowledge), "LearnRecipe", new[] { typeof(Recipe) });
                var load = AccessTools.DeclaredMethod(typeof(CharacterRecipeKnowledge), "LoadRecipe", Type.EmptyTypes);
                var unpause = AccessTools.DeclaredMethod(typeof(NetworkLevelLoader), "UnPauseGameplay", new[] { typeof(string) });
                var joined = AccessTools.DeclaredMethod(typeof(NetworkLevelLoader), "OnPhotonPlayerConnected", new[] { typeof(PhotonPlayer) });
                if (learn == null || load == null || unpause == null || joined == null) throw new MissingMethodException("Recipe synchronization callbacks");
                harmony.Patch(learn, prefix: Patch("BeforeLearn"), postfix: Patch("AfterLearn"));
                harmony.Patch(load, postfix: Patch("ScheduleSync"));
                harmony.Patch(unpause, postfix: Patch("ScheduleSync"));
                harmony.Patch(joined, postfix: Patch("ScheduleSync"));
                PhotonNetwork.OnEventCall += OnEvent;
                log.LogInfo("Shared Recipes ready for online and local co-op. Joining players receive the host's known recipes.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Shared Recipes synchronization could not initialize. " + error);
            }
        }

        private static HarmonyMethod Patch(string name) { return new HarmonyMethod(typeof(SharedRecipeCoop), name); }

        private static void BeforeLearn(CharacterRecipeKnowledge __instance, Recipe __0, out bool __state)
        {
            __state = false;
            if (applying || !__0 || !GameplayReady() || !(bool)loadedField.GetValue(__instance)) return;
            var owner = ownerField.GetValue(__instance) as Character;
            if (owner && owner.IsLocalPlayer && owner.Initialized)
                __state = !__instance.IsRecipeLearned(__0.UID);
        }

        private static void AfterLearn(CharacterRecipeKnowledge __instance, Recipe __0, bool __state)
        {
            if (!__state || !__instance.IsRecipeLearned(__0.UID)) return;
            string id = __0.UID;
            if (!ValidId(id)) return;
            try
            {
                RefreshRoom();
                LearnLocally(LocalKnowledge(), new[] { id });
                if (room != null) Send(Learned, new[] { id });
            }
            catch (Exception error) { log.LogWarning("Could not share the newly learned recipe. " + error); }
        }

        private static void OnEvent(byte code, object payload, int sender)
        {
            if (code != EventCode) return;
            var data = payload as object[];
            if (data == null || data.Length != 3 || (data[0] as string) != Protocol || !(data[1] is byte)) return;
            var ids = data[2] as string[];
            if (ids == null || ids.Length > BatchSize) return;
            RefreshRoom();
            if (room == null || !OtherPlayer(sender)) return;

            byte kind = (byte)data[1];
            if (kind == RequestHost && PhotonNetwork.isMasterClient && ids.Length == 0)
                waitingGuests.Add(sender);
            else if (kind == Learned || (kind == HostRecipes && !PhotonNetwork.isMasterClient && sender == hostId))
            {
                foreach (string id in ids)
                    if (pending.Count < MaxQueuedRecipes && ValidId(id)) pending.Add(id);
            }
            else if (kind == HostComplete && !PhotonNetwork.isMasterClient && sender == hostId && ids.Length == 0)
                hostComplete = true;
            else return;
            ScheduleSync();
        }

        private static void RefreshRoom()
        {
            Room active = PhotonNetwork.inRoom && !PhotonNetwork.offlineMode ? PhotonNetwork.room : null;
            int master = active != null && PhotonNetwork.masterClient != null ? PhotonNetwork.masterClient.ID : 0;
            if (!ReferenceEquals(active, room))
            {
                pending.Clear();
                waitingGuests.Clear();
                room = active;
                hostComplete = false;
                nextHostRequest = 0;
            }
            if (master == hostId) return;
            hostId = master;
            hostComplete = false;
            nextHostRequest = 0;
        }

        private static bool OtherPlayer(int actor)
        {
            return PhotonNetwork.playerList.Any(player => player != null && !player.IsLocal && player.ID == actor);
        }

        private static void ScheduleSync()
        {
            if (pumping) return;
            pumping = true;
            runner.StartCoroutine(Synchronize());
        }

        private static IEnumerator Synchronize()
        {
            try
            {
                yield return null;
                float deadline = Time.realtimeSinceStartup + 20f;
                do
                {
                    if (SyncReadyPlayers()) yield break;
                    yield return new WaitForSecondsRealtime(0.5f);
                } while (Time.realtimeSinceStartup < deadline);
            }
            finally { pumping = false; }
        }

        private static bool SyncReadyPlayers()
        {
            try
            {
                RefreshRoom();
                if (!GameplayReady()) return false;
                var local = LocalKnowledge();
                if (local.Count == 0) return false;
                if (local.Count > 1) LearnLocally(local, AllRecipes(local));
                if (room == null) return true;

                LearnLocally(local, pending);
                pending.Clear();
                foreach (int guest in waitingGuests.ToArray())
                    if (!OtherPlayer(guest) || SendHostRecipes(guest, local)) waitingGuests.Remove(guest);
                if (PhotonNetwork.isMasterClient) return waitingGuests.Count == 0;
                if (hostComplete) return true;
                if (hostId > 0 && Time.realtimeSinceStartup >= nextHostRequest)
                {
                    Send(RequestHost, new string[0], hostId);
                    nextHostRequest = Time.realtimeSinceStartup + 2f;
                }
                return false;
            }
            catch (Exception error)
            {
                log.LogWarning("Shared Recipes synchronization failed. " + error);
                return true;
            }
        }

        private static bool SendHostRecipes(int guest, List<CharacterRecipeKnowledge> local)
        {
            if (!PhotonNetwork.isMasterClient) return true;
            var ids = AllRecipes(local).ToArray();
            for (int start = 0; start < ids.Length; start += BatchSize)
            {
                var batch = new string[Math.Min(BatchSize, ids.Length - start)];
                Array.Copy(ids, start, batch, 0, batch.Length);
                if (!Send(HostRecipes, batch, guest)) return false;
            }
            return Send(HostComplete, new string[0], guest);
        }

        private static bool Send(byte kind, string[] ids, int target = 0)
        {
            var options = new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            if (target != 0) options.TargetActors = new[] { target };
            return PhotonNetwork.RaiseEvent(EventCode, new object[] { Protocol, kind, ids }, true, options);
        }

        private static bool GameplayReady()
        {
            return NetworkLevelLoader.Instance && NetworkLevelLoader.Instance.IsOverallLoadingDone &&
                !NetworkLevelLoader.Instance.IsGameplayLoading && CharacterManager.Instance && RecipeManager.Instance != null;
        }

        private static List<CharacterRecipeKnowledge> LocalKnowledge()
        {
            var knowledge = new List<CharacterRecipeKnowledge>();
            foreach (string uid in CharacterManager.Instance.PlayerCharacters.Values)
            {
                var player = CharacterManager.Instance.GetCharacter(uid);
                if (!player || !player.IsLocalPlayer || !player.Initialized || !player.Inventory) continue;
                var recipes = player.Inventory.RecipeKnowledge;
                if (recipes && (bool)loadedField.GetValue(recipes) && !knowledge.Contains(recipes)) knowledge.Add(recipes);
            }
            return knowledge;
        }

        private static HashSet<string> AllRecipes(List<CharacterRecipeKnowledge> players)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var player in players)
                foreach (string id in player.GetLearnedItemUIDs())
                    if (ValidId(id)) ids.Add(id);
            return ids;
        }

        private static void LearnLocally(List<CharacterRecipeKnowledge> local, IEnumerable<string> ids)
        {
            applying = true;
            try
            {
                var definitions = (Dictionary<string, Recipe>)definitionsField.GetValue(RecipeManager.Instance);
                if (definitions == null) return;
                foreach (string id in ids)
                {
                    Recipe recipe;
                    if (!definitions.TryGetValue(id, out recipe) || !recipe) continue;
                    foreach (var player in local)
                        if (!player.IsRecipeLearned(id)) player.LearnRecipe(recipe);
                }
            }
            finally { applying = false; }
        }

        private static bool ValidId(string id) { return !string.IsNullOrEmpty(id) && id.Length <= 128; }
    }
}
