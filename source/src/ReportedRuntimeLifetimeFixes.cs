using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class ReportedRuntimeLifetimeFixes
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.ReportedRuntimeLifetime";
        static FieldInfo characterField, statusesField;
        internal static void Install(string managed, ManualLogSource logger)
        {
            var harmony = new Harmony(Owner); harmony.UnpatchSelf();
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) throw new InvalidOperationException("Unsupported native game build.");
                characterField = AccessTools.Field(typeof(StatusEffectManager), "m_character");
                statusesField = AccessTools.Field(typeof(StatusEffectManager), "m_statuses");
                if (characterField == null || characterField.FieldType != typeof(Character) ||
                    statusesField == null || statusesField.FieldType != typeof(DictionaryExt<UID, StatusEffect>))
                    throw new InvalidOperationException("Native pending-status fields differ from the verified build.");
                var iterator = typeof(StatusEffectManager).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)
                    .Single(t => t.Name.StartsWith("<DelayedStatusActivation>", StringComparison.Ordinal));
                harmony.Patch(AccessTools.Method(iterator, "MoveNext"), transpiler: new HarmonyMethod(typeof(ReportedRuntimeLifetimeFixes), "PendingStatus"));
                harmony.Patch(AccessTools.Method(typeof(VFXFadeLight), "FadeRoutine"), postfix: new HarmonyMethod(typeof(ReportedRuntimeLifetimeFixes), "GuardFade"));
                harmony.Patch(AccessTools.Method(typeof(WeaponTrail), "UpdateTrail"), prefix: new HarmonyMethod(typeof(ReportedRuntimeLifetimeFixes), "EnsureTrailMesh"));
                logger.LogInfo("Reported runtime lifetime guards ready: missing fade lights, removed pending statuses, and uninitialized weapon trail meshes.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Reported runtime lifetime guards inactive; original behavior retained. " + ex);
            }
        }
        static void GuardFade(Light __0, ref IEnumerator __result) { __result = FadeWhileAlive(__0, __result); }
        static bool EnsureTrailMesh(WeaponTrail __instance, ref Mesh ___mesh)
        {
            if (!__instance) return false;
            if (___mesh) return true;
            var filter = __instance.GetComponent<MeshFilter>();
            if (!filter) return false;
            // Item updates may reach an inactive visual before its Awake. Use
            // the same per-instance MeshFilter mesh that native Awake acquires.
            ___mesh = filter.mesh;
            return ___mesh;
        }
        static IEnumerator FadeWhileAlive(Light light, IEnumerator original)
        {
            try { while (light && original.MoveNext()) yield return original.Current; }
            finally { var disposable = original as IDisposable; if (disposable != null) disposable.Dispose(); }
        }
        static bool PendingStillRegistered(StatusEffectManager manager, StatusEffect status)
        {
            if (!manager || !status) return false;
            var character = (Character)characterField.GetValue(manager);
            if (!character || !character.Stats) return false;
            var statuses = (DictionaryExt<UID, StatusEffect>)statusesField.GetValue(manager);
            StatusEffect registered;
            return statuses != null && statuses.TryGetValue(status.UID, out registered) && registered == status;
        }
        static IEnumerable<CodeInstruction> PendingStatus(IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase __originalMethod)
        {
            var code = instructions.ToList();
            var callback = AccessTools.Field(typeof(StatusEffectManager), "onStatusActivated");
            var status = AccessTools.Field(__originalMethod.DeclaringType, "_status");
            var alive = AccessTools.PropertyGetter(typeof(Character), "Alive");
            int notify = code.FindIndex(c => c.opcode == OpCodes.Ldfld && Equals(c.operand, callback)) - 1;
            int owner = code.FindIndex(c => c.Calls(alive)) - 2;
            if (status == null || status.FieldType != typeof(StatusEffect) || notify < 0 || owner <= notify ||
                code[notify].opcode != OpCodes.Ldloc_1 || code[owner].opcode != OpCodes.Ldloc_1 ||
                code[owner + 1].opcode != OpCodes.Ldfld || !Equals(code[owner + 1].operand, characterField) ||
                code.Count(c => c.Calls(alive)) != 1 || code.Count(c => c.opcode == OpCodes.Ldfld && Equals(c.operand, callback)) != 1 ||
                code[code.Count - 2].opcode != OpCodes.Ldc_I4_0 || code.Last().opcode != OpCodes.Ret || code.Any(c => c.blocks.Count != 0))
                throw new InvalidOperationException("Pending status iterator differs from the verified layout.");
            Label finish = generator.DefineLabel(); code[code.Count - 2].labels.Add(finish);
            // Check both sides of the notification: a listener can remove or
            // replace the pending status before native activation/cleanup resumes.
            foreach (int index in new[] { owner, notify })
            {
                var first = new CodeInstruction(OpCodes.Ldloc_1);
                first.labels.AddRange(code[index].labels); code[index].labels.Clear();
                code.InsertRange(index, new[] { first, new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldfld, status),
                    new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ReportedRuntimeLifetimeFixes), "PendingStillRegistered")),
                    new CodeInstruction(OpCodes.Brfalse, finish) });
            }
            return code;
        }
    }
}
