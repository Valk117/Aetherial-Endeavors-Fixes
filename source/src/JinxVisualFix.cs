using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class JinxVisualFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.JinxVisual";
        static ManualLogSource log; static bool reported;
        static readonly string[] Hexes = { "Burn", "Chill", "Doom", "Curse", "Haunted" };
        internal static void Install(ManualLogSource logger)
        {
            var harmony = new Harmony(Owner); harmony.UnpatchSelf(); log = logger;
            if (!MendicantsCompatibility.MergedJinxReady) return;
            try
            {
                harmony.Patch(AccessTools.Method(typeof(AddStatusEffectRandom), "ActivateLocally", new[] { typeof(Character), typeof(object[]) }),
                    transpiler: new HarmonyMethod(typeof(JinxVisualFix), "Transpile"));
                logger.LogInfo("Merged Jinx optional visual guard ready.");
            }
            catch (Exception ex) { harmony.UnpatchSelf(); logger.LogWarning("Jinx visual guard inactive; original visuals retained. " + ex); }
        }
        static void PlayOptional(AddStatusEffectRandom effect, int slot, Character affected)
        {
            var item = effect.SourceSynchronizer as Item;
            bool known = MendicantsCompatibility.MergedJinxReady && item && item.ItemID == 8201000 &&
                effect.Statuses != null && effect.Statuses.Length == Hexes.Length &&
                effect.Statuses.Select(s => s ? s.IdentifierName : "").SequenceEqual(Hexes);
            var visuals = effect.VfxSystems;
            if (known && (visuals == null || slot < 0 || slot >= visuals.Length || !visuals[slot]))
            {
                if (!reported && log != null) { reported = true; log.LogInfo("Merged Jinx has a missing optional visual; native hex application and remaining skill effects continue."); }
                return;
            }
            // Unknown effects and valid visuals keep the original behavior.
            visuals[slot].Play(affected, null);
        }
        internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var field = AccessTools.Field(typeof(AddStatusEffectRandom), "VfxSystems");
            var play = AccessTools.Method(typeof(VFXSystem), "Play", new[] { typeof(Character), typeof(Character) });
            var found = new List<int>();
            for (int n = 0; n + 6 < code.Count; n++)
                if (code[n].opcode == OpCodes.Ldarg_0 && code[n + 1].opcode == OpCodes.Ldfld && Equals(code[n + 1].operand, field) &&
                    code[n + 2].opcode == OpCodes.Ldloc_0 && code[n + 3].opcode == OpCodes.Ldelem_Ref && code[n + 4].opcode == OpCodes.Ldarg_1 &&
                    code[n + 5].opcode == OpCodes.Ldnull && code[n + 6].Calls(play)) found.Add(n);
            if (found.Count != 1) throw new InvalidOperationException("Random-status visual tail differs from the verified layout.");
            int index = found[0];
            if (code.Skip(index + 1).Take(6).Any(c => c.labels.Count != 0 || c.blocks.Count != 0)) throw new InvalidOperationException("Unexpected boundary inside the random-status visual tail.");
            var first = new CodeInstruction(OpCodes.Ldarg_0); first.labels.AddRange(code[index].labels); first.blocks.AddRange(code[index].blocks);
            code.RemoveRange(index, 7);
            code.InsertRange(index, new[] { first, new CodeInstruction(OpCodes.Ldloc_0), new CodeInstruction(OpCodes.Ldarg_1), new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(JinxVisualFix), "PlayOptional")) });
            return code;
        }
    }
}
