using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class OnHitActorLifetimeFix
    {
        static MethodInfo nativeApply;
        static Action<object, EffectSynchronizer.EffectCategories[], Character, Vector3, Vector3> apply;
        internal static void Install(string managed, ManualLogSource log)
        {
            Harmony h = null;
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) return;
                var a = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(x => x.GetName().Name == "SideLoader_ExtendedEffects");
                if (a == null) return;
                string hash;
                using (var f = File.OpenRead(a.Location)) using (var sha = SHA256.Create())
                    hash = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                if (hash != "0f72d4dc45abac91f3d3a4b865c1e359a382d556341ccf91bd6c65bcf2d264a4")
                    throw new InvalidOperationException("Unsupported extended hit-effects build.");
                var parent = a.GetType("SideLoader_ExtendedEffects.Containers.ParentEffect", true);
                nativeApply = parent.GetMethod("Apply", new[] { typeof(EffectSynchronizer.EffectCategories[]), typeof(Character), typeof(Vector3), typeof(Vector3) });
                var onHit = AccessTools.DeclaredMethod(a.GetType("SideLoader_ExtendedEffects.Containers.Triggers.OnHitEffect", true), "OnEvent");
                if (nativeApply == null || nativeApply.ReturnType != typeof(void) || onHit == null || onHit.ReturnType != typeof(void))
                    throw new InvalidOperationException("Extended hit-effects API changed.");
                var signature = new[] { typeof(object), typeof(EffectSynchronizer.EffectCategories[]), typeof(Character), typeof(Vector3), typeof(Vector3) };
                var call = new DynamicMethod("AEF_OriginalHitApply", typeof(void), signature, typeof(OnHitActorLifetimeFix).Module, true);
                var il = call.GetILGenerator();
                il.Emit(OpCodes.Ldarg_0); il.Emit(OpCodes.Castclass, parent);
                il.Emit(OpCodes.Ldarg_1); il.Emit(OpCodes.Ldarg_2); il.Emit(OpCodes.Ldarg_3); il.Emit(OpCodes.Ldarg_S, (byte)4);
                il.Emit(OpCodes.Callvirt, nativeApply); il.Emit(OpCodes.Ret);
                apply = (Action<object, EffectSynchronizer.EffectCategories[], Character, Vector3, Vector3>)call.CreateDelegate(typeof(Action<object, EffectSynchronizer.EffectCategories[], Character, Vector3, Vector3>));
                h = new Harmony("Outwardz.AetherialEndeavorsFixes.OnHitActorLifetime");
                h.Patch(onHit, transpiler: new HarmonyMethod(typeof(OnHitActorLifetimeFix), "Transpile"));
                log.LogInfo("Extended hit-effects actor guard ready: missing attackers are skipped without interrupting effects on the surviving target.");
            }
            catch (Exception ex)
            {
                if (h != null) h.UnpatchSelf();
                log.LogWarning("Extended hit-effects actor guard could not start; original event handling retained. " + ex);
            }
        }
        internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> input)
        {
            var code = input.ToList();
            var safe = typeof(OnHitActorLifetimeFix).GetMethod("ApplyToActor", BindingFlags.Static | BindingFlags.NonPublic);
            int count = 0;
            foreach (var i in code) if (i.Calls(nativeApply)) { i.opcode = OpCodes.Call; i.operand = safe; count++; }
            if (count != 3) throw new InvalidOperationException("Expected three exact OnHit actor applications.");
            return code;
        }
        static void ApplyToActor(object effect, EffectSynchronizer.EffectCategories[] categories, Character actor, Vector3 position, Vector3 direction)
        {
            if (!actor) return;
            apply(effect, categories, actor, position, direction);
        }
    }
}
