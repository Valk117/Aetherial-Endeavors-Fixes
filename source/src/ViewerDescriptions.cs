using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    // Viewer 2.0.1 uses a different UI. Leave its DLL, filter and scrolling add-ons intact.
    internal static class ViewerDescriptions
    {
        internal const string Viewer201 = "17f982504f9c8d2963f35bc9bb66d91ef34cd3554b0abe7b1a9dec765aaf8b29";

        internal static void Install(Assembly assembly, ManualLogSource log)
        {
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.ViewerDescriptions");
            try
            {
                foreach (var name in new[] {"EnchantmentInformationHelper", "ItemEnchantmentInformationHelper"})
                {
                    var type = assembly.GetType("OutwardEnchantmentsViewer.Utility.Helpers." + name, true);
                    var method = AccessTools.DeclaredMethod(type, "GetAddStatusEffectsDescription", new[] { typeof(AddStatusEffect[]) });
                    harmony.Patch(method, transpiler: new HarmonyMethod(typeof(ViewerDescriptions), "ReadStatusNames"));
                }
                log.LogInfo("Enchantments Viewer 2.0.1 random status descriptions ready in both panels.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Viewer status descriptions inactive: " + ex.Message);
            }
        }

        static IEnumerable<CodeInstruction> ReadStatusNames(IEnumerable<CodeInstruction> instructions)
        {
            var body = new List<CodeInstruction>(instructions);
            var field = AccessTools.Field(typeof(AddStatusEffect), "Status");
            var getter = AccessTools.PropertyGetter(typeof(StatusEffect), "StatusName");
            var read = AccessTools.DeclaredMethod(typeof(ViewerDescriptions), "StatusName");
            int count = 0;
            for (int i = 1; i < body.Count; ++i)
            {
                var load = body[i - 1];
                var call = body[i];
                if (load.opcode != OpCodes.Ldfld || !field.Equals(load.operand) ||
                    call.opcode != OpCodes.Callvirt || !getter.Equals(call.operand)) continue;
                // Keep the branch labels, exception boundaries and effect object on the stack.
                load.opcode = OpCodes.Nop;
                load.operand = null;
                call.opcode = OpCodes.Call;
                call.operand = read;
                ++count;
            }
            if (count != 3) throw new InvalidOperationException("Unexpected Viewer status access count.");
            return body;
        }

        static string StatusName(AddStatusEffect effect)
        {
            if (!effect) return "[missing effect]";
            var random = effect as AddStatusEffectRandom;
            if (!random) return effect.Status ? effect.Status.StatusName : "[missing status reference]";
            var choices = random.Statuses;
            if (choices == null || choices.Length == 0) return "[missing random statuses]";
            int index = random.ForceID;
            if (index >= 0)
                return index < choices.Length && choices[index] ? choices[index].StatusName : "[invalid forced status]";
            var names = new List<string>();
            foreach (var value in choices)
                if (value) names.Add(value.StatusName);
            if (names.Count == 0) return "[missing random statuses]";
            return names.Count == 1 ? names[0] : "one of: " + string.Join(", ", names.ToArray());
        }
    }
}
