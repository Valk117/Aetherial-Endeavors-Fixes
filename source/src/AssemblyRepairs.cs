using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ValCoopCompatibility
{
    // Only called after the engine matches the entire input file's SHA-256.
    public static class AssemblyRepairs
    {
        public static string[] ReferenceDirectories = new string[0];
        public static string[] ProfileReferenceDirectories = new string[0];
        public static byte[] Repair(byte[] source, string repairId)
        {
            using (var resolver = new DefaultAssemblyResolver())
            using (var input = new MemoryStream(source))
            {
                foreach (var directory in ReferenceDirectories.Concat(ProfileReferenceDirectories).Distinct()) resolver.AddSearchDirectory(directory);
                using (var assembly = AssemblyDefinition.ReadAssembly(input, new ReaderParameters { AssemblyResolver = resolver }))
                {
                if (repairId == "customattributes-leech") RepairLeech(assembly.MainModule);
                else if (repairId == "dragonknight-helper")
                {
                    if (!FindType(assembly.MainModule,"LastStand.LastStandEffect").Methods.Any(m=>m.Name=="ValCoop_MakeStatusEffectPrefab")) RepairDragonKnight(assembly.MainModule);
                    if (FindType(assembly.MainModule,"LastStand.LastStandEffect").Methods.Single(m=>m.Name=="OnPacksLoaded").Body.Instructions.Any(i=>i.OpCode==OpCodes.Ldstr && (string)i.Operand=="LastStandEffect")) ExtraRepairs.DragonIcon(assembly.MainModule);
                }
                else if (repairId == "skiplogos-field") RepairSkipLogos(assembly.MainModule);
                else if (repairId == "extended-event-log") ExtraRepairs.ExtendedEffects(assembly.MainModule);
                else if (repairId == "npc-loot-iteration") ExtraRepairs.NpcLoot(assembly.MainModule);
                else if (repairId == "sideloader-content") ExtraRepairs.SideLoader(assembly.MainModule);
                else if (repairId == "vendavel-after-load") ExtraRepairs.VendavelAfterLoad(assembly.MainModule);
                else if (repairId == "communicator-optional-overrides") ExtraRepairs.OptionalOverrides(assembly.MainModule);
                else if (repairId == "enchantments-viewer-descriptions") Repairs015.Viewer(assembly.MainModule);
                else if (repairId.StartsWith("deferred-runic-")) Repairs015.DeferredRunicVisuals(assembly.MainModule);
                else if (repairId == "crusader-effect-name") Repairs015.EffectName(assembly.MainModule,"MakeOnConsecrationAllyPrefab");
                else if (repairId == "relic-effect-name") Repairs015.EffectName(assembly.MainModule,"MakeCurseOfVulnrability");
                else if (repairId == "martial-owner") Repairs016.MartialOwner(assembly.MainModule);
                else if (repairId == "banker-collision")
                {
                    if(!assembly.MainModule.Types.Any(t=>t.FullName=="AetherialInjected.Bank016")) Repairs016.Bank(assembly.MainModule);
                    Repairs021.BankDialogue(assembly.MainModule);
                }
                else if (repairId == "banker-town-only") Repairs021.BankPlacement(assembly.MainModule);
                else if (repairId == "shared-recipes-join") SharedRecipeSyncRepair.Apply(assembly.MainModule);
                else if (repairId == "flame-anor-tag") Repairs016.FlameTag(assembly.MainModule);
                else if (repairId == "base-damage-preview") Repairs019.BaseDamage(module: assembly.MainModule);
                else if (repairId == "champions-vigil-effect") Repairs020.ChampionsVigil(assembly.MainModule);
                else if (repairId == "shinobi-cooldown-owner") Repairs022.ShinobiCooldownOwner(assembly.MainModule);
                else if (repairId == "attributes-font") StartupRepairs058.Attributes(assembly.MainModule);
                else if (repairId == "crusaders-start") StartupRepairs058.Crusaders(assembly.MainModule);
                else if (repairId == "immersive-clock") StartupRepairs058.Clock(assembly.MainModule);
                else throw new InvalidOperationException("Unknown assembly repair: " + repairId);
                using (var output = new MemoryStream())
                {
                    assembly.Write(output, new WriterParameters { Timestamp = BitConverter.ToUInt32(source, BitConverter.ToInt32(source, 0x3c) + 8) });
                    return output.ToArray();
                }
                }
            }
        }

        static TypeDefinition FindType(ModuleDefinition module, string name)
        {
            var found = AllTypes(module.Types).Where(t => t.FullName == name).ToArray();
            Require(found.Length == 1, "Expected one type: " + name);
            return found[0];
        }

        static IEnumerable<TypeDefinition> AllTypes(IEnumerable<TypeDefinition> types)
        {
            foreach (var type in types)
            {
                yield return type;
                foreach (var nested in AllTypes(type.NestedTypes)) yield return nested;
            }
        }

        public static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        // Cecil does not automatically widen existing short branches after insertions.
        public static void WidenBranches(MethodDefinition method)
        {
            foreach (var instruction in method.Body.Instructions)
            {
                switch (instruction.OpCode.Code)
                {
                    case Code.Br_S: instruction.OpCode = OpCodes.Br; break;
                    case Code.Brtrue_S: instruction.OpCode = OpCodes.Brtrue; break;
                    case Code.Brfalse_S: instruction.OpCode = OpCodes.Brfalse; break;
                    case Code.Beq_S: instruction.OpCode = OpCodes.Beq; break;
                    case Code.Bne_Un_S: instruction.OpCode = OpCodes.Bne_Un; break;
                    case Code.Bge_S: instruction.OpCode = OpCodes.Bge; break;
                    case Code.Bge_Un_S: instruction.OpCode = OpCodes.Bge_Un; break;
                    case Code.Bgt_S: instruction.OpCode = OpCodes.Bgt; break;
                    case Code.Bgt_Un_S: instruction.OpCode = OpCodes.Bgt_Un; break;
                    case Code.Ble_S: instruction.OpCode = OpCodes.Ble; break;
                    case Code.Ble_Un_S: instruction.OpCode = OpCodes.Ble_Un; break;
                    case Code.Blt_S: instruction.OpCode = OpCodes.Blt; break;
                    case Code.Blt_Un_S: instruction.OpCode = OpCodes.Blt_Un; break;
                    case Code.Leave_S: instruction.OpCode = OpCodes.Leave; break;
                }
            }
        }

        static void CopyBody(MethodDefinition from, MethodDefinition to)
        {
            Require(from.Body.ExceptionHandlers.Count == 0, "Unexpected exception handler in template.");
            var body = new Mono.Cecil.Cil.MethodBody(to);
            to.Body = body;
            body.InitLocals = from.Body.InitLocals;
            body.MaxStackSize = Math.Max(from.Body.MaxStackSize, 8);
            var variables = new Dictionary<VariableDefinition, VariableDefinition>();
            foreach (var variable in from.Body.Variables)
            {
                var copy = new VariableDefinition(variable.VariableType);
                variables.Add(variable, copy);
                body.Variables.Add(copy);
            }
            var instructions = new Dictionary<Instruction, Instruction>();
            foreach (var instruction in from.Body.Instructions)
            {
                var copy = Instruction.Create(OpCodes.Nop);
                copy.OpCode = instruction.OpCode;
                instructions.Add(instruction, copy);
                body.Instructions.Add(copy);
            }
            foreach (var instruction in from.Body.Instructions)
            {
                object operand = instruction.Operand;
                if (operand is Instruction) operand = instructions[(Instruction)operand];
                else if (operand is Instruction[]) operand = ((Instruction[])operand).Select(i => instructions[i]).ToArray();
                else if (operand is VariableDefinition) operand = variables[(VariableDefinition)operand];
                else if (operand is ParameterDefinition) operand = to.Parameters[((ParameterDefinition)operand).Index];
                instructions[instruction].Operand = operand;
            }
            WidenBranches(to);
        }

        static void RepairLeech(ModuleDefinition module)
        {
            var baseType = FindType(module, "CustomAttributes.CustomAttributesBase");
            var component = FindType(module, "CustomAttributes.CustomAttributeComponent");
            var hit = FindType(module, "CustomAttributes.CustomAttributeManager/Character_ReceiveHit");
            var critEvent = baseType.Fields.Single(f => f.Name == "OnCharacterCritEvent");
            var instance = baseType.Fields.Single(f => f.Name == "Instance");
            Require(!baseType.Fields.Any(f => f.Name == "OnCharacterLeechEvent"), "Leech event already exists.");
            var eventType = critEvent.FieldType as GenericInstanceType;
            Require(eventType != null && eventType.GenericArguments.Count == 3 &&
                eventType.GenericArguments[2].FullName == "System.Single", "Unexpected event signature.");
            var leechEvent = new FieldDefinition("OnCharacterLeechEvent", Mono.Cecil.FieldAttributes.Public, eventType);
            baseType.Fields.Add(leechEvent);
            var doLeech = component.Methods.Single(m => m.Name == "DoLeech" && m.Parameters.Count == 1);
            Require(doLeech.Parameters[0].ParameterType.FullName == "System.Single", "Unexpected DoLeech signature.");
            var withTarget = new MethodDefinition("ValCoop_DoLeechWithTarget", doLeech.Attributes, doLeech.ReturnType);
            withTarget.Parameters.Add(new ParameterDefinition("totalDamage", Mono.Cecil.ParameterAttributes.None, module.TypeSystem.Single));
            withTarget.Parameters.Add(new ParameterDefinition("enemy", Mono.Cecil.ParameterAttributes.None, eventType.GenericArguments[1]));
            component.Methods.Add(withTarget);
            CopyBody(doLeech, withTarget);
            Require(withTarget.Body.Variables.Count == 4 && withTarget.Body.Variables[1].VariableType.FullName == "System.Single", "Leech amount local changed.");
            var getter = component.Methods.Single(m => m.Name == "get_parentPlayer");
            var prefix = hit.Methods.Single(m => m.Name == "Prefix");
            var invokes = prefix.Body.Instructions.Select(i => i.Operand as MethodReference)
                .Where(m => m != null && m.Name == "Invoke" && m.DeclaringType.FullName == eventType.FullName).ToArray();
            Require(invokes.Length > 0, "Cannot reuse event Invoke signature.");
            var restorations = withTarget.Body.Instructions.Where(i =>
            {
                var m = i.Operand as MethodReference;
                return m != null && m.DeclaringType.FullName == "CharacterStats" &&
                    (m.Name == "AffectStamina" || m.Name == "RestaureMana");
            }).ToArray();
            Require(restorations.Length == 2, "Expected two leech recovery branches.");
            var il = withTarget.Body.GetILProcessor();
            foreach (var restoration in restorations)
            {
                var done = Instruction.Create(OpCodes.Nop);
                var hasBase = Instruction.Create(OpCodes.Ldfld, leechEvent);
                var hasDelegate = Instruction.Create(OpCodes.Ldarg_0);
                var block = new[] {
                    Instruction.Create(OpCodes.Ldloc, withTarget.Body.Variables[1]),
                    Instruction.Create(OpCodes.Ldc_R4, 0f),
                    Instruction.Create(OpCodes.Ble_Un, done),
                    Instruction.Create(OpCodes.Ldsfld, instance),
                    Instruction.Create(OpCodes.Dup),
                    Instruction.Create(OpCodes.Brtrue, hasBase),
                    Instruction.Create(OpCodes.Pop),
                    Instruction.Create(OpCodes.Br, done),
                    hasBase,
                    Instruction.Create(OpCodes.Dup),
                    Instruction.Create(OpCodes.Brtrue, hasDelegate),
                    Instruction.Create(OpCodes.Pop),
                    Instruction.Create(OpCodes.Br, done),
                    hasDelegate,
                    Instruction.Create(OpCodes.Call, getter),
                    Instruction.Create(OpCodes.Ldarg_2),
                    Instruction.Create(OpCodes.Ldloc, withTarget.Body.Variables[1]),
                    Instruction.Create(OpCodes.Callvirt, invokes[0]),
                    done
                };
                var cursor = restoration;
                foreach (var item in block) { il.InsertAfter(cursor, item); cursor = item; }
            }
            // Preserve the public one-argument method for every existing caller.
            doLeech.Body = new Mono.Cecil.Cil.MethodBody(doLeech);
            var wrapper = doLeech.Body.GetILProcessor();
            wrapper.Emit(OpCodes.Ldarg_0);
            wrapper.Emit(OpCodes.Ldarg_1);
            wrapper.Emit(OpCodes.Ldnull);
            wrapper.Emit(OpCodes.Call, withTarget);
            wrapper.Emit(OpCodes.Ret);
            var calls = prefix.Body.Instructions.Where(i =>
            {
                var m = i.Operand as MethodReference;
                return m != null && m.FullName == doLeech.FullName;
            }).ToArray();
            Require(calls.Length == 1 && prefix.Parameters[0].ParameterType.FullName == "Character", "Expected one player-hit leech call.");
            // Existing stack contains the component and damage. Add the hit target.
            prefix.Body.GetILProcessor().InsertBefore(calls[0], Instruction.Create(OpCodes.Ldarg, prefix.Parameters[0]));
            calls[0].Operand = withTarget;
            WidenBranches(prefix);
        }

        static void RepairDragonKnight(ModuleDefinition module)
        {
            var owner = FindType(module, "LastStand.LastStandEffect");
            var factory = owner.Methods.Single(m => m.Name == "MakeLastStandDamagePrefab");
            var call = factory.Body.Instructions.Single(i => i.Operand is MethodReference &&
                ((MethodReference)i.Operand).Name == "MakeStatusEffectPrefab");
            var original = (MethodReference)call.Operand;
            Require(original.Parameters.Count == 13 && original.ReturnType.FullName == "StatusEffect", "Unexpected helper call.");
            var bridge = new MethodDefinition("ValCoop_MakeStatusEffectPrefab", Mono.Cecil.MethodAttributes.Private | Mono.Cecil.MethodAttributes.Static, original.ReturnType);
            foreach (var p in original.Parameters)
                bridge.Parameters.Add(new ParameterDefinition(p.Name, Mono.Cecil.ParameterAttributes.None, p.ParameterType));
            owner.Methods.Add(bridge);
            bridge.Body.InitLocals = true;
            var info = new VariableDefinition(module.ImportReference(typeof(MethodInfo)));
            bridge.Body.Variables.Add(info);
            var il = bridge.Body.GetILProcessor();
            var fallback = Instruction.Create(OpCodes.Nop);
            var missing = Instruction.Create(OpCodes.Nop);
            EmitFindHelper(module, il, original, true);
            il.Emit(OpCodes.Stloc, info);
            il.Emit(OpCodes.Ldloc, info);
            il.Emit(OpCodes.Brfalse, fallback);
            EmitInvokeHelper(module, il, bridge, info, true);
            il.Append(fallback);
            EmitFindHelper(module, il, original, false);
            il.Emit(OpCodes.Stloc, info);
            il.Emit(OpCodes.Ldloc, info);
            il.Emit(OpCodes.Brfalse, missing);
            EmitInvokeHelper(module, il, bridge, info, false);
            il.Append(missing);
            il.Emit(OpCodes.Ldstr, "ValCoop: TinyHelper exposes neither supported status-effect factory signature.");
            il.Emit(OpCodes.Newobj, module.ImportReference(typeof(MissingMethodException).GetConstructor(new[] { typeof(string) })));
            il.Emit(OpCodes.Throw);
            call.Operand = bridge;
        }

        static void EmitFindHelper(ModuleDefinition module, ILProcessor il, MethodReference original, bool newSignature)
        {
            var getType = module.ImportReference(typeof(Type).GetMethod("GetTypeFromHandle"));
            il.Emit(OpCodes.Ldtoken, original.DeclaringType);
            il.Emit(OpCodes.Call, getType);
            il.Emit(OpCodes.Ldstr, "MakeStatusEffectPrefab");
            il.Emit(OpCodes.Ldc_I4, original.Parameters.Count + (newSignature ? 1 : 0));
            il.Emit(OpCodes.Newarr, module.ImportReference(typeof(Type)));
            for (int i = 0; i < original.Parameters.Count + (newSignature ? 1 : 0); i++)
            {
                il.Emit(OpCodes.Dup);
                il.Emit(OpCodes.Ldc_I4, i);
                il.Emit(OpCodes.Ldtoken, i < original.Parameters.Count ? original.Parameters[i].ParameterType : module.TypeSystem.String);
                il.Emit(OpCodes.Call, getType);
                il.Emit(OpCodes.Stelem_Ref);
            }
            il.Emit(OpCodes.Callvirt, module.ImportReference(typeof(Type).GetMethod("GetMethod", new[] { typeof(string), typeof(Type[]) })));
        }

        static void EmitInvokeHelper(ModuleDefinition module, ILProcessor il, MethodDefinition bridge, VariableDefinition info, bool newSignature)
        {
            il.Emit(OpCodes.Ldloc, info);
            il.Emit(OpCodes.Ldnull);
            il.Emit(OpCodes.Ldc_I4, bridge.Parameters.Count + (newSignature ? 1 : 0));
            il.Emit(OpCodes.Newarr, module.TypeSystem.Object);
            for (int i = 0; i < bridge.Parameters.Count; i++)
            {
                var parameter = bridge.Parameters[i];
                il.Emit(OpCodes.Dup);
                il.Emit(OpCodes.Ldc_I4, i);
                il.Emit(OpCodes.Ldarg, parameter);
                if (parameter.ParameterType.IsValueType) il.Emit(OpCodes.Box, parameter.ParameterType);
                il.Emit(OpCodes.Stelem_Ref);
            }
            // The additional rootPath parameter remains null, the newer helper's default.
            il.Emit(OpCodes.Callvirt, module.ImportReference(typeof(MethodBase).GetMethod("Invoke", new[] { typeof(object), typeof(object[]) })));
            il.Emit(OpCodes.Castclass, bridge.ReturnType);
            il.Emit(OpCodes.Ret);
        }

        static void RepairSkipLogos(ModuleDefinition module)
        {
            var owner = FindType(module, "SkipLogos.SkipLogos");
            var field = owner.Fields.Single(f => f.Name == "fieldStartupVideoDone");
            var awake = owner.Methods.Single(m => m.Name == "Awake");
            var discarded = awake.Body.Instructions.Single(i => i.OpCode.Code == Code.Pop &&
                i.Previous.Operand is MethodReference && ((MethodReference)i.Previous.Operand).Name == "GetField");
            discarded.OpCode = OpCodes.Stsfld;
            discarded.Operand = field;
            var patches = owner.NestedTypes.Where(t => t.Name == "StartupVideo_Awake" || t.Name == "StartupVideo_Start")
                .Select(t => t.Methods.Single(m => m.Name == "Patch")).ToArray();
            Require(patches.Length == 2, "Expected two startup hooks.");
            foreach (var patch in patches)
            {
                var load = patch.Body.Instructions.Single(i => i.OpCode.Code == Code.Ldsfld && ((FieldReference)i.Operand).Name == field.Name);
                var il = patch.Body.GetILProcessor();
                var continuation = load.Next;
                var cursor = load;
                foreach (var instruction in new[] {
                    Instruction.Create(OpCodes.Dup), Instruction.Create(OpCodes.Brtrue, continuation),
                    Instruction.Create(OpCodes.Pop), Instruction.Create(OpCodes.Ret) })
                { il.InsertAfter(cursor, instruction); cursor = instruction; }
                WidenBranches(patch);
            }
        }
    }
}
