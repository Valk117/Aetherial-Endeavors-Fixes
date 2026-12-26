using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class QuickSlotLoadFix
    {
        static FieldInfo slots;
        static ManualLogSource log;
        static readonly HashSet<string> reported = new HashSet<string>();
        internal static void Install(string managed, ManualLogSource logger)
        {
            Harmony harmony = null;
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) { logger.LogWarning("Quick-slot loading fix inactive: unsupported game build."); return; }
                slots = typeof(CharacterQuickSlotManager).GetField("m_quickSlots", BindingFlags.Instance | BindingFlags.NonPublic);
                var type = typeof(Character).GetNestedType("<ApplyQuickSlotsCoroutine>d__595", BindingFlags.NonPublic);
                var method = type == null ? null : type.GetMethod("MoveNext", BindingFlags.Instance | BindingFlags.NonPublic);
                if (slots == null || slots.FieldType != typeof(QuickSlot[]) || method == null || method.ReturnType != typeof(bool))
                    throw new InvalidOperationException("Quick-slot save-loading layout differs from the tested build.");
                log = logger;
                harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.QuickSlotLoad");
                harmony.Patch(method, transpiler: new HarmonyMethod(typeof(QuickSlotLoadFix).GetMethod("Transpile", BindingFlags.Static | BindingFlags.NonPublic)));
                logger.LogInfo("Quick-slot loading fix ready: unavailable saved slots are skipped; valid slots and saved data are retained.");
            }
            catch (Exception ex)
            {
                if (harmony != null) harmony.UnpatchSelf();
                logger.LogWarning("Quick-slot loading fix could not start; original loader retained. " + ex);
            }
        }
        static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var get = typeof(CharacterQuickSlotManager).GetMethod("GetQuickSlot", new[] { typeof(int) });
            var sites = code.Where(i => i.opcode == OpCodes.Callvirt && Equals(i.operand, get)).ToArray();
            if (get == null || sites.Length != 1) throw new InvalidOperationException("Quick-slot load call differs from the tested build.");
            sites[0].opcode = OpCodes.Call;
            sites[0].operand = typeof(QuickSlotLoadFix).GetMethod("AvailableSlot", BindingFlags.NonPublic | BindingFlags.Static);
            return code;
        }
        static QuickSlot AvailableSlot(CharacterQuickSlotManager manager, int index)
        {
            if (!manager) return null;
            var array = slots.GetValue(manager) as QuickSlot[];
            if (array != null && index >= 0 && index < array.Length) return manager.GetQuickSlot(index);
            var key = index + "/" + (array == null ? "uninitialized" : array.Length.ToString());
            if (log != null && reported.Count < 16 && reported.Add(key))
                log.LogWarning("Skipped unavailable saved quick-slot index " + index + " (current count " + (array == null ? "uninitialized" : array.Length.ToString()) + "). Other assignments continue; the saved record was not edited.");
            return null;
        }
    }
}
