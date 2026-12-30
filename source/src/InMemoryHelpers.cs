using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ValCoopCompatibility
{
    // Copy only local code into the in-memory target. Read the same patcher BepInEx
    // loaded from its own patchers directory. Reject a changed module identity.
    internal static class InMemoryHelpers
    {
        private static void Require(bool value, string message) { AssemblyRepairs.Require(value, message); }

        internal static TypeDefinition Copy(ModuleDefinition target, string typeName)
        {
            var known = target.GetTypeReferences().GroupBy(t => t.FullName)
                .ToDictionary(g => g.Key, g => g.First().Scope);
            foreach (var t in target.GetTypes()) known[t.FullName] = target;
            IMetadataScope scope;
            if (known.TryGetValue("AddStatusEffect", out scope))
                known["AddStatusEffectRandom"] = scope;
            if (known.TryGetValue("UnityEngine.Collider", out scope))
            {
                known["UnityEngine.CapsuleCollider"] = scope;
                known["UnityEngine.CharacterController"] = scope;
            }
            var owner = typeof(InMemoryHelpers).Assembly;
            using (var source = AssemblyDefinition.ReadAssembly(owner.Location))
            {
                Require(source.MainModule.Mvid == owner.ManifestModule.ModuleVersionId,
                    "Patcher changed during startup. Restart the game.");
                Require(typeName.StartsWith("AetherialInjected.", StringComparison.Ordinal), "Unexpected helper type");
                var old = source.MainModule.Types.Single(t => t.FullName == typeName);
                // Preserve the original type identities of the tested transforms.
                var attrs = (old.Attributes & ~TypeAttributes.VisibilityMask) | TypeAttributes.Public;
                var copy = new TypeDefinition(old.Namespace, old.Name, attrs, target.TypeSystem.Object);
                target.Types.Add(copy);
                known[copy.FullName] = target;
                foreach (var field in old.Fields)
                    copy.Fields.Add(new FieldDefinition(field.Name, field.Attributes, target.ImportReference(field.FieldType)));
                foreach (var method in old.Methods)
                {
                    var clone = new MethodDefinition(method.Name, method.Attributes, target.ImportReference(method.ReturnType));
                    foreach (var parameter in method.Parameters)
                        clone.Parameters.Add(new ParameterDefinition(parameter.Name, parameter.Attributes,
                            target.ImportReference(parameter.ParameterType)));
                    copy.Methods.Add(clone);
                    CopyBody(target, method, clone);
                }

                // Cecil first imports references with the patcher's scope. Rebind
                // each one against the supported assembly before emitting any IL.
                Action<TypeReference> map = null;
                map = type =>
                {
                    if (type == null || type is GenericParameter || type is TypeDefinition) return;
                    var generic = type as GenericInstanceType;
                    if (generic != null)
                        foreach (var arg in generic.GenericArguments) map(arg);
                    var spec = type as TypeSpecification;
                    if (spec != null) { map(spec.ElementType); return; }
                    if (type.DeclaringType != null) map(type.DeclaringType);
                    const string contracts = "AetherialContracts";
                    if (type.Namespace == contracts) type.Namespace = "";
                    else if (type.Namespace.StartsWith(contracts + ".", StringComparison.Ordinal))
                        type.Namespace = type.Namespace.Substring(contracts.Length + 1);
                    IMetadataScope binding;
                    if (known.TryGetValue(type.FullName, out binding)) type.Scope = binding;
                    else Require(type.Scope.Name != source.Name.Name, "Unknown compatibility type " + type.FullName);
                };
                foreach (var field in copy.Fields) map(field.FieldType);
                foreach (var method in copy.Methods)
                {
                    map(method.ReturnType);
                    foreach (var parameter in method.Parameters) map(parameter.ParameterType);
                    foreach (var variable in method.Body.Variables) map(variable.VariableType);
                    foreach (var handler in method.Body.ExceptionHandlers) map(handler.CatchType);
                    foreach (var instruction in method.Body.Instructions)
                    {
                        var call = instruction.Operand as MethodReference;
                        if (call != null)
                        {
                            var generic = call as GenericInstanceMethod;
                            if (generic != null)
                                foreach (var arg in generic.GenericArguments) map(arg);
                            map(call.DeclaringType);
                            map(call.ReturnType);
                            foreach (var parameter in call.Parameters) map(parameter.ParameterType);
                        }
                        var field = instruction.Operand as FieldReference;
                        if (field != null) { map(field.DeclaringType); map(field.FieldType); }
                        map(instruction.Operand as TypeReference);
                    }
                }
                foreach (var reference in target.AssemblyReferences.Where(r => r.Name == source.Name.Name).ToArray())
                    target.AssemblyReferences.Remove(reference);
                return copy;
            }
        }

        static void CopyBody(ModuleDefinition target, MethodDefinition original, MethodDefinition clone)
        {
            var body = original.Body;
            clone.Body = new MethodBody(clone) { InitLocals = body.InitLocals, MaxStackSize = body.MaxStackSize };
            foreach (var v in body.Variables)
                clone.Body.Variables.Add(new VariableDefinition(target.ImportReference(v.VariableType)));

            // Allocate the destinations first so forward branches and switch
            // targets are valid even when their operands haven't been copied yet.
            var instructions = new Dictionary<Instruction, Instruction>();
            foreach (var i in body.Instructions)
            {
                var next = Instruction.Create(OpCodes.Nop);
                next.OpCode = i.OpCode;
                instructions.Add(i, next);
                clone.Body.Instructions.Add(next);
            }
            foreach (var i in body.Instructions)
            {
                object value = i.Operand;
                if (value is Instruction) value = instructions[(Instruction)value];
                else if (value is Instruction[]) value = ((Instruction[])value).Select(x => instructions[x]).ToArray();
                else if (value is VariableDefinition) value = clone.Body.Variables[((VariableDefinition)value).Index];
                else if (value is ParameterDefinition) value = clone.Parameters[((ParameterDefinition)value).Index];
                else if (value is MethodReference) value = target.ImportReference((MethodReference)value);
                else if (value is FieldReference) value = target.ImportReference((FieldReference)value);
                else if (value is TypeReference) value = target.ImportReference((TypeReference)value);
                instructions[i].Operand = value;
            }
            foreach (var h in body.ExceptionHandlers)
                clone.Body.ExceptionHandlers.Add(new ExceptionHandler(h.HandlerType) {
                    TryStart = instructions[h.TryStart],
                    TryEnd = h.TryEnd == null ? null : instructions[h.TryEnd],
                    HandlerStart = instructions[h.HandlerStart],
                    HandlerEnd = h.HandlerEnd == null ? null : instructions[h.HandlerEnd],
                    FilterStart = h.FilterStart == null ? null : instructions[h.FilterStart],
                    CatchType = h.CatchType == null ? null : target.ImportReference(h.CatchType)
                });
        }
    }
}
