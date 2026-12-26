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
    internal static class StatusActivationVisualFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.StatusActivationVisual";
        internal static void Install(string managed, ManualLogSource logger)
        {
            var harmony = new Harmony(Owner); harmony.UnpatchSelf();
            try
            {
                using (var stream = File.OpenRead(Path.Combine(managed, "Assembly-CSharp.dll"))) using (var sha = SHA256.Create())
                    if (BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() != "01acb2e4bf1026868f021233bbd923f50a4d971e24582412879cca955f7adfa7")
                        throw new InvalidOperationException("Unsupported game assembly.");
                harmony.Patch(AccessTools.Method(typeof(StatusEffect), "Activate", new[] { typeof(Character), typeof(bool) }),
                    transpiler: new HarmonyMethod(typeof(StatusActivationVisualFix), "Transpile"));
                logger.LogInfo("Status activation visual guard ready: self-removed statuses no longer initialize visuals after their effects finish.");
            }
            catch (Exception ex) { harmony.UnpatchSelf(); logger.LogWarning("Status activation visual guard inactive; original activation retained. " + ex); }
        }
        // Leave all normal/activation effects in their native order. Only the
        // later visual block is skipped when those effects deactivated this
        // status and cleared its affected character.
        internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = instructions.ToList();
            var fx = AccessTools.Field(typeof(StatusEffect), "m_fxTrans");
            int first = code.FindIndex(c => c.opcode == OpCodes.Ldfld && Equals(c.operand, fx));
            var sync = AccessTools.Method(typeof(EffectSynchronizer), "SynchronizeEffects", new[] { typeof(EffectSynchronizer.EffectCategories) });
            if (first < 1 || code[first - 1].opcode != OpCodes.Ldarg_0 || code[first + 1].opcode != OpCodes.Ldnull ||
                code.Take(first).Count(c => c.Calls(sync)) != 3 || code.Count(c => c.opcode == OpCodes.Ret) != 1 || code.Any(c => c.blocks.Count != 0))
                throw new InvalidOperationException("Status activation visual boundary differs from the verified layout.");
            int index = first - 1;
            var end = generator.DefineLabel(); code.Single(c => c.opcode == OpCodes.Ret).labels.Add(end);
            var guard = new CodeInstruction(OpCodes.Ldarg_0); guard.labels.AddRange(code[index].labels); code[index].labels.Clear();
            code.InsertRange(index, new[] { guard, new CodeInstruction(OpCodes.Call, AccessTools.PropertyGetter(typeof(StatusEffect), "IsActive")), new CodeInstruction(OpCodes.Brfalse, end) });
            return code;
        }
    }
}
