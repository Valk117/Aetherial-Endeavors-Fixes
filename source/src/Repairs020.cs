using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ValCoopCompatibility
{
    internal static class Repairs020
    {
        // The engine verifies the entire Champions 1.1.0 input before this runs.
        // Preserve the public effect key, donor scene and existing alias. Add
        // the exact particle-object names found in Definitive Edition's scene.
        internal static void ChampionsVigil(ModuleDefinition module)
        {
            var type = module.Types.Single(t => t.FullName == "Champions_of_Elatt.SceneFXLibrary");
            var method = type.Methods.Single(m => m.Name == ".cctor");
            var code = method.Body.Instructions;
            var key = code.Single(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "VigilCorruption (1)");
            int n = code.IndexOf(key);
            AssemblyRepairs.Require(code[n+1].OpCode == OpCodes.Ldstr && (string)code[n+1].Operand == "AntiqueField", "Vigil donor scene differs");
            AssemblyRepairs.Require(code[n+2].OpCode == OpCodes.Ldc_I4_1 && code[n+3].OpCode == OpCodes.Newarr, "Vigil alias allocation differs");
            AssemblyRepairs.Require(code[n+4].OpCode == OpCodes.Dup && code[n+5].OpCode == OpCodes.Ldc_I4_0 && code[n+6].OpCode == OpCodes.Ldstr && (string)code[n+6].Operand == "VigilCorruption" && code[n+7].OpCode == OpCodes.Stelem_Ref, "Vigil original alias differs");
            var ctor = code[n+8];
            AssemblyRepairs.Require(ctor.OpCode == OpCodes.Newobj && ((MethodReference)ctor.Operand).DeclaringType.FullName == "Champions_of_Elatt.SceneFXLibrary/Known", "Vigil constructor differs");
            code[n+2].OpCode = OpCodes.Ldc_I4_3;
            var il = method.Body.GetILProcessor();
            string[] names = { "Particle System (VigilCorruption) (1)", "Particle System (VigilCorruption)" };
            for (int j = 0; j < names.Length; j++)
            {
                il.InsertBefore(ctor, Instruction.Create(OpCodes.Dup));
                il.InsertBefore(ctor, Instruction.Create(OpCodes.Ldc_I4, j+1));
                il.InsertBefore(ctor, Instruction.Create(OpCodes.Ldstr, names[j]));
                il.InsertBefore(ctor, Instruction.Create(OpCodes.Stelem_Ref));
            }
        }
    }
}
