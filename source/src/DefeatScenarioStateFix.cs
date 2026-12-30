using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.SceneManagement;

namespace AetherialEndeavorsFixes
{
    internal static class DefeatScenarioStateFix
    {
        static readonly FieldInfo CurrentContainer = AccessTools.Field(typeof(DefeatScenariosManager), "m_scerariosContainer");
        static readonly FieldInfo DefeatTravel = AccessTools.Field(typeof(DefeatScenariosManager), "m_loadedSceneForDefeat");
        static readonly FieldInfo EventTable = AccessTools.Field(typeof(DefeatScenariosContainer), "m_eventChances");
        static readonly FieldInfo EventChances = AccessTools.Field(typeof(RandomTable), "m_chances");
        static readonly MethodInfo NativeApply = AccessTools.Method(typeof(DefeatScenariosContainer), "LoadEventSaveData", new[] { typeof(string) });
        static readonly ConditionalWeakTable<DefeatScenariosManager, SavedArea> SavedAreas = new ConditionalWeakTable<DefeatScenariosManager, SavedArea>();
        static ManualLogSource log;

        sealed class SavedArea
        {
            internal int Handle;
            internal string Name;
            internal string Data;
        }

        internal static void Install(string managed, ManualLogSource logger)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            if (CurrentContainer == null || DefeatTravel == null || EventTable == null || EventChances == null || NativeApply == null)
            {
                logger.LogWarning("Defeat scenario state fix inactive: native table layout changed.");
                return;
            }
            log = logger;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.DefeatScenarioState");
            try
            {
                harmony.Patch(AccessTools.Method(typeof(DefeatScenariosManager), "LoadSaveData", new[] { typeof(string) }),
                    postfix: new HarmonyMethod(typeof(DefeatScenarioStateFix), "RememberArea"));
                harmony.Patch(AccessTools.Method(typeof(DefeatScenariosManager), "ContainerReady", new[] { typeof(DefeatScenariosContainer) }),
                    transpiler: new HarmonyMethod(typeof(DefeatScenarioStateFix), "RouteCachedData"));
                logger.LogInfo("Defeat scenario state fix ready: saved tables follow their area.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Defeat scenario state fix could not start. " + error);
            }
        }

        static void RememberArea(DefeatScenariosManager __instance, string __0)
        {
            SavedAreas.Remove(__instance);
            if (string.IsNullOrEmpty(__0)) return;
            var scene = SceneManager.GetActiveScene();
            var container = CurrentContainer.GetValue(__instance) as DefeatScenariosContainer;
            if (!scene.IsValid() || !scene.isLoaded || !container || container.gameObject.scene != scene) return;
            SavedAreas.Add(__instance, new SavedArea { Handle = scene.handle, Name = scene.name, Data = __0 });
        }

        static IEnumerable<CodeInstruction> RouteCachedData(IEnumerable<CodeInstruction> input)
        {
            var code = input.ToList();
            var call = code.Single(instruction => instruction.Calls(NativeApply));
            var loadManager = new CodeInstruction(OpCodes.Ldarg_0);
            loadManager.labels.AddRange(call.labels);
            loadManager.blocks.AddRange(call.blocks);
            call.labels.Clear();
            call.blocks.Clear();
            code.Insert(code.IndexOf(call), loadManager);
            call.opcode = OpCodes.Call;
            call.operand = AccessTools.Method(typeof(DefeatScenarioStateFix), "ApplyCachedData");
            return code;
        }

        static void ApplyCachedData(DefeatScenariosContainer container, string data, DefeatScenariosManager manager)
        {
            SavedArea prior;
            var loader = NetworkLevelLoader.Instance;
            if (container && loader && loader.InLoading && SavedAreas.TryGetValue(manager, out prior) && ReferenceEquals(prior.Data, data))
            {
                var destination = container.gameObject.scene;
                bool followingDefeat = (bool)DefeatTravel.GetValue(manager);
                // The original callback still schedules the selected defeat scenario. During defeat travel, skip
                // only a mismatched table that the base game would already reject without applying any data.
                if (destination.IsValid() && destination.handle != prior.Handle &&
                    (!followingDefeat || HasDifferentSlotCount(container, data)))
                {
                    log.LogDebug("Skipped stale defeat scenario table from " + prior.Name + " while entering " + destination.name + " (after defeat: " + followingDefeat + ").");
                    return;
                }
            }
            container.LoadEventSaveData(data);
        }

        static bool HasDifferentSlotCount(DefeatScenariosContainer container, string data)
        {
            var table = EventTable.GetValue(container);
            var chances = table == null ? null : EventChances.GetValue(table) as IList;
            if (chances == null || string.IsNullOrEmpty(data)) return false;
            int slots = 1;
            foreach (char value in data) if (value == '|') slots++;
            return slots != chances.Count;
        }
    }
}
