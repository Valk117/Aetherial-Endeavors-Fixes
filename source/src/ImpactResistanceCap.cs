using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    // Preserve stored statistics and bound only the effective native mitigation.
    internal static class ImpactResistanceCap
    {
        internal const string Owner = "Outwardz.AetherialEndeavorsFixes.ImpactResistanceCap";
        internal static void Install(string managed, ManualLogSource log)
        {
            var harmony = new Harmony(Owner);
            harmony.UnpatchSelf();
            try
            {
                string file = Path.Combine(managed, "Assembly-CSharp.dll");
                using (var stream = File.OpenRead(file))
                using (var sha = SHA256.Create())
                    if (BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() !=
                        "01acb2e4bf1026868f021233bbd923f50a4d971e24582412879cca955f7adfa7")
                        throw new InvalidOperationException("Unsupported game assembly.");
                harmony.Patch(AccessTools.Method(typeof(CharacterStats), "GetMitigatedImpact", new[] { typeof(Tag[]), typeof(float), typeof(bool) }),
                    transpiler: new HarmonyMethod(typeof(ImpactResistanceCap), "Transpile"));
                log.LogInfo("Impact resistance calculation guarded against values above 100; stored resistance is preserved.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Impact resistance correction inactive; original calculation retained. " + ex);
            }
        }
        // Bound only the local mitigation factor, including the native blocking
        // bonus. Do not change equipment, buffs, the character stat or damage.
        // NaN/negative resistance retain their native behavior.
        internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = instructions.ToList();
            var matches = new List<int>();
            for (int n = 2; n + 4 < code.Count; n++)
                if (code[n - 2].opcode == OpCodes.Ldarg_2 &&
                    code[n - 1].opcode == OpCodes.Ldc_R4 && (float)code[n - 1].operand == 1f &&
                    code[n].opcode == OpCodes.Ldloc_0 &&
                    code[n + 1].opcode == OpCodes.Ldc_R4 && (float)code[n + 1].operand == .01f &&
                    code[n + 2].opcode == OpCodes.Mul && code[n + 3].opcode == OpCodes.Sub && code[n + 4].opcode == OpCodes.Mul)
                    matches.Add(n);
            if (matches.Count != 1) throw new InvalidOperationException("Impact mitigation instruction shape differs from the verified calculation.");
            // Returning exact zero avoids both the negative multiplier above
            // 100 and extended-precision residue at exactly 100. Below 100
            // (including NaN), every original arithmetic instruction remains.
            if (code.Count(c => c.opcode == OpCodes.Ret) != 1 || code.Any(c => c.blocks.Count != 0))
                throw new InvalidOperationException("Unexpected impact calculation control flow.");
            int index = matches[0] - 2;
            var resume = generator.DefineLabel();
            var guard = new CodeInstruction(OpCodes.Ldloc_0); guard.labels.AddRange(code[index].labels); code[index].labels.Clear(); code[index].labels.Add(resume);
            code.InsertRange(index, new[] { guard, new CodeInstruction(OpCodes.Ldc_R4, 100f), new CodeInstruction(OpCodes.Blt_Un, resume), new CodeInstruction(OpCodes.Ldc_R4, 0f), new CodeInstruction(OpCodes.Ret) });
            return code;
        }
    }
}
