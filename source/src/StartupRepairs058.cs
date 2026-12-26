using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ValCoopCompatibility
{
    // Called only after RepairEngine verifies the exact DLL. Keep old repairs on both
    // upgrade and fresh installs, and produce identical bytes along either path.
    internal static class StartupRepairs058
    {
        internal const string Attributes57 = "485fcf14e423ab05c9fcb903518ec7e9d2183feaf9c4afaa626848d2a2e9dc75";
        internal const string Crusaders57 = "2c09aa923037b1702fd08b442465f3e2265e50f4d8fb5b33f5edc1117d925922";

        internal static byte[] Upgrade(byte[] input, string previousId, string previousHash, string id)
        {
            if (RepairEngine.Hash(input) != previousHash)
                input = AssemblyRepairs.Repair(input, previousId);
            AssemblyRepairs.Require(RepairEngine.Hash(input) == previousHash, "Unexpected prior repair for " + previousId);
            return AssemblyRepairs.Repair(input, id);
        }

        internal static void Crusaders(ModuleDefinition module)
        {
            var plugin = module.GetType("CrusadersEquipment.CrusadersEquipment");
            var awake = plugin.Methods.Single(m => m.Name == "Awake");
            var before = plugin.Methods.Single(m => m.Name == "OnBeforePacksLoaded");
            var setup = awake.Body.Instructions.Where(i => i.OpCode == OpCodes.Call &&
                ((MethodReference)i.Operand).Name == "MakeEnchant").ToArray();
            var expected = new[] { "Doomsayer", "Lingering", "Expertise", "Footwork", "AegisRing", "FlameOfAnor" };
            AssemblyRepairs.Require(setup.Select(i => ((MethodReference)i.Operand).DeclaringType.Name).SequenceEqual(expected)
                && awake.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldftn && i.Operand == before)
                && before.Body.Instructions.Count(i => i.OpCode == OpCodes.Ret) == 1, "Unexpected Crusaders Equipment lifecycle.");
            // This existing once-only callback runs with tags available, before the
            // template pass consumes enchantment recipes. Leave proficiency hooks in Awake.
            var destination = before.Body.GetILProcessor();
            var end = before.Body.Instructions.Last();
            AssemblyRepairs.Require(end.OpCode == OpCodes.Ret, "Unexpected pre-pack return.");
            foreach (var instruction in setup)
            {
                var method = (MethodReference)instruction.Operand;
                AssemblyRepairs.Require(!method.HasThis && !method.HasParameters && method.ReturnType.MetadataType == MetadataType.Void,
                    "Unexpected enchantment registration signature.");
                destination.InsertBefore(end, Instruction.Create(OpCodes.Call, method));
                instruction.OpCode = OpCodes.Nop;
                instruction.Operand = null;
            }
        }

        internal static void Clock(ModuleDefinition module)
        {
            var plugin = module.GetType("ImmersiveTime.ImmersiveTime");
            var labels = plugin.NestedTypes.Single(t => t.Name == "TranslationLabels");
            var initializer = plugin.Methods.Single(m => m.IsConstructor && m.IsStatic);
            var tables = plugin.Fields.Where(f => f.Name == "OutdoorTime" || f.Name == "IndoorTime").ToArray();
            var writes = initializer.Body.Instructions.Where(i => i.OpCode == OpCodes.Stsfld).ToArray();
            AssemblyRepairs.Require(tables.Length == 2 && writes.Length == 2 &&
                tables.All(f => f.IsStatic && f.IsInitOnly && writes.Count(i => i.Operand == f) == 1),
                "Unexpected time table initializer.");
            // Move the *original* table initializer and fields to a lazy nested type.
            // No BeforeFieldInit: only a map/quest display reading a table may fetch
            // localized strings. Neither plugin creation nor a save touches the tables.
            var holder = new TypeDefinition("", "AE_TimeTables", TypeAttributes.NestedPrivate |
                TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.Class, module.TypeSystem.Object);
            plugin.NestedTypes.Add(holder);
            labels.IsBeforeFieldInit = false;
            foreach (var f in tables)
            {
                plugin.Fields.Remove(f);
                f.IsAssembly = true;
                holder.Fields.Add(f);
            }
            plugin.Methods.Remove(initializer);
            holder.Methods.Add(initializer);
            AssemblyRepairs.Require(plugin.NestedTypes.SelectMany(t => t.Methods).Where(m => m.HasBody)
                .SelectMany(m => m.Body.Instructions).Count(i => i.OpCode == OpCodes.Ldsfld &&
                    tables.Contains(i.Operand as FieldDefinition)) == 4, "Unexpected time table reads.");
        }

        internal static void Attributes(ModuleDefinition module)
        {
            var display = module.GetType("CustomAttributes.TextDisplayManager");
            var init = display.Methods.Single(m => m.Name == "Init");
            var borrow = display.Methods.Single(m => m.Name == "BorrowOrCreateTexts");
            var font = display.Fields.Single(f => f.Name == "DefaultFont");
            var list = init.Body.Instructions;
            var start = list.Single(i => i.OpCode == OpCodes.Call &&
                ((MethodReference)i.Operand).Name == "FindObjectsOfTypeAll");
            var search = list.SkipWhile(i => i != start).ToArray();
            AssemblyRepairs.Require(search.Last().OpCode == OpCodes.Ret && search[search.Length-2].Operand == font &&
                search[search.Length-3].OpCode == OpCodes.Call, "Unexpected attribute font lookup.");
            var first = (GenericInstanceMethod)search[search.Length-3].Operand;
            AssemblyRepairs.Require(first.Name == "First" && first.GenericArguments.Single().FullName == "UnityEngine.Font"
                && first.Parameters.Count == 2, "Unexpected font predicate.");
            // Only this predicate overload is used to find the preferred font.
            first.ElementMethod.Name = "FirstOrDefault";
            var hasObject = module.GetMemberReferences().OfType<MethodReference>().First(m =>
                m.DeclaringType.FullName == "UnityEngine.Object" && m.Name == "op_Implicit");
            var ensure = new MethodDefinition("AE_ResolveFont", MethodAttributes.Private | MethodAttributes.Static, module.TypeSystem.Void);
            display.Methods.Add(ensure);
            var il = ensure.Body.GetILProcessor();
            il.Emit(OpCodes.Ldsfld, font);
            il.Emit(OpCodes.Call, hasObject);
            il.Emit(OpCodes.Brtrue, search.Last());
            foreach (var op in search) { list.Remove(op); il.Append(op); }
            list.Add(Instruction.Create(OpCodes.Ret));

            // A different UI pack can omit Philosopher. Use Unity's built-in font
            // for that request, and try the preferred one again on the next popup.
            var builtin = new MethodReference("GetBuiltinResource", module.TypeSystem.Void,
                ((MethodReference)start.Operand).DeclaringType) { HasThis = false };
            var generic = new GenericParameter("T", builtin);
            builtin.GenericParameters.Add(generic);
            builtin.ReturnType = generic;
            builtin.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));
            var getFont = new GenericInstanceMethod(builtin);
            getFont.GenericArguments.Add(font.FieldType);
            var resolve = new MethodDefinition("AE_PopupFont", MethodAttributes.Private | MethodAttributes.Static, font.FieldType);
            display.Methods.Add(resolve);
            var get = resolve.Body.GetILProcessor();
            get.Emit(OpCodes.Call, ensure);
            get.Emit(OpCodes.Ldsfld, font);
            get.Emit(OpCodes.Call, hasObject);
            var preferred = Instruction.Create(OpCodes.Ldsfld, font);
            get.Emit(OpCodes.Brtrue, preferred);
            get.Emit(OpCodes.Ldstr, "Arial.ttf");
            get.Emit(OpCodes.Call, getFont);
            get.Emit(OpCodes.Ret);
            get.Append(preferred);
            get.Emit(OpCodes.Ret);

            var ops = borrow.Body.Instructions;
            var load = ops.Single(i => i.OpCode == OpCodes.Ldsfld && i.Operand == font);
            var setter = (MethodReference)load.Next.Operand;
            AssemblyRepairs.Require(setter.Name == "set_font", "Unexpected font assignment.");
            load.OpCode = OpCodes.Call;
            load.Operand = resolve;
            var reused = ops.First(i => i.OpCode == OpCodes.Stloc_3);
            AssemblyRepairs.Require(borrow.Body.Variables[3].VariableType.FullName == "UnityEngine.UI.Text", "Unexpected pooled text slot.");
            var b = borrow.Body.GetILProcessor();
            var next = reused.Next;
            b.InsertBefore(next, Instruction.Create(OpCodes.Ldloc_3));
            b.InsertBefore(next, Instruction.Create(OpCodes.Call, resolve));
            b.InsertBefore(next, Instruction.Create(OpCodes.Callvirt, setter));
            AssemblyRepairs.WidenBranches(borrow);
        }
    }
}
