using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class SerializedStatusLookupFix
    {
        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.SerializedStatusLookup");
            try
            {
                var restore = AccessTools.DeclaredMethod(typeof(StatusEffectManager), "AddStatusEffect", new[] { typeof(string), typeof(string[]) });
                var hook = new HarmonyMethod(typeof(SerializedStatusLookupFix), "GuardResolvedStatus");
                harmony.Patch(restore, transpiler: hook);
                log.LogInfo("Serialized status lookup guard ready for saves and network status data.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Serialized status lookup guard is inactive. " + ex.Message);
            }
        }

        static IEnumerable<CodeInstruction> GuardResolvedStatus(IEnumerable<CodeInstruction> code)
        {
            var original = AccessTools.DeclaredMethod(typeof(StatusEffectManager), "AddStatusEffect",
                new[] { typeof(StatusEffect), typeof(Character), typeof(string[]) });
            var replacement = AccessTools.DeclaredMethod(typeof(SerializedStatusLookupFix), "AddResolvedStatus");
            int matches = 0;
            foreach (var instruction in code)
            {
                if (instruction.Calls(original))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = replacement;
                    matches++;
                }
                yield return instruction;
            }
            if (matches != 1) throw new InvalidOperationException("Unexpected serialized status lookup.");
        }

        static StatusEffect AddResolvedStatus(StatusEffectManager manager, StatusEffect status, Character dealer, string[] data)
        {
            // The original lookup already reports missing identifiers. A missing prefab has nothing to restore.
            return status ? manager.AddStatusEffect(status, dealer, data) : null;
        }
    }
}
