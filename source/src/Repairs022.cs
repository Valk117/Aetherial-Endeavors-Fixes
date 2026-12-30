using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ValCoopCompatibility
{
    internal static class Repairs022
    {
        internal static void ShinobiCooldownOwner(ModuleDefinition module)
        {
            var type = module.GetTypes().Single(t => t.FullName == "Shinobi.ShinobiNinjutsuManager/Skill_InCooldown");
            var prefix = type.Methods.Single(m => m.Name == "Prefix");
            AssemblyRepairs.Require(prefix.IsStatic && prefix.ReturnType.FullName == "System.Boolean" &&
                prefix.Parameters.Count == 2 && prefix.Parameters[0].ParameterType.FullName == "System.Boolean&" &&
                prefix.Parameters[1].ParameterType.FullName == "Skill" && prefix.HasBody &&
                prefix.Body.ExceptionHandlers.Count == 0, "Unexpected Shinobi cooldown patch signature.");
            var code = prefix.Body.Instructions;
            var owner = code[1].Operand as MethodReference;
            var local = code[2].Operand as MethodReference;
            AssemblyRepairs.Require(code[0].OpCode == OpCodes.Ldarg_1 && code[1].OpCode == OpCodes.Callvirt &&
                owner != null && owner.FullName == "Character EffectSynchronizer::get_OwnerCharacter()" &&
                code[2].OpCode == OpCodes.Callvirt && local != null &&
                local.FullName == "System.Boolean Character::get_IsLocalPlayer()" &&
                code[3].OpCode == OpCodes.Brfalse, "Unexpected Shinobi cooldown owner check.");
            var fallback = code[code.Count - 2];
            AssemblyRepairs.Require(fallback.OpCode == OpCodes.Ldc_I4_1 && code.Last().OpCode == OpCodes.Ret &&
                code[3].Operand == fallback, "Unexpected Shinobi native-cooldown fallback.");
            var exists = code.Select(i => i.Operand as MethodReference).Single(m => m != null &&
                m.FullName == "System.Boolean UnityEngine.Object::op_Implicit(UnityEngine.Object)");

            // Harmony's true return leaves the game's InCooldown method running.
            // A skill prefab, loading skill or destroyed owner has no custom
            // player cooldown state yet. Preserve the existing fallback and all
            // owned-skill branches, using Unity's destroyed-object semantics.
            var first = code[0];
            var il = prefix.Body.GetILProcessor();
            foreach (var instruction in new[] {
                Instruction.Create(OpCodes.Ldarg_1),
                Instruction.Create(OpCodes.Call, exists),
                Instruction.Create(OpCodes.Brfalse, fallback),
                Instruction.Create(OpCodes.Ldarg_1),
                Instruction.Create(OpCodes.Callvirt, owner),
                Instruction.Create(OpCodes.Call, exists),
                Instruction.Create(OpCodes.Brfalse, fallback)
            }) il.InsertBefore(first, instruction);
            AssemblyRepairs.WidenBranches(prefix);
        }
    }
}
