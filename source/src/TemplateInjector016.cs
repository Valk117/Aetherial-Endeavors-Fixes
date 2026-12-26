using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
namespace ValCoopCompatibility { public static class TemplateInjector016 {
static void Require(bool value,string message){AssemblyRepairs.Require(value,message);}
static IEnumerable<TypeDefinition> Types(IEnumerable<TypeDefinition> ts){foreach(var t in ts){yield return t;foreach(var n in Types(t.NestedTypes))yield return n;}}
        public static TypeDefinition Inject(ModuleDefinition target,string typeName,string resource)
        {
            var known=target.GetTypeReferences().GroupBy(t=>t.FullName).ToDictionary(g=>g.Key,g=>g.First().Scope);
            foreach(var t in Types(target.Types))known[t.FullName]=target;
            // These compile-time stand-ins are actual game types, not injected classes.
            if(known.ContainsKey("AddStatusEffect"))known["AddStatusEffectRandom"]=known["AddStatusEffect"];
            using(var stream=typeof(TemplateInjector016).Assembly.GetManifestResourceStream(resource+".dll"))
            using(var source=AssemblyDefinition.ReadAssembly(stream))
            {
                var old=source.MainModule.Types.Single(t=>t.FullName==typeName);
                var copy=new TypeDefinition(old.Namespace,old.Name,old.Attributes,target.TypeSystem.Object);
                target.Types.Add(copy);known[copy.FullName]=target;
                foreach(var field in old.Fields)copy.Fields.Add(new FieldDefinition(field.Name,field.Attributes,target.ImportReference(field.FieldType)));
                foreach(var method in old.Methods)
                {
                    var m=new MethodDefinition(method.Name,method.Attributes,target.ImportReference(method.ReturnType));
                    foreach(var p in method.Parameters)m.Parameters.Add(new ParameterDefinition(p.Name,p.Attributes,target.ImportReference(p.ParameterType)));
                    copy.Methods.Add(m);
                }
                foreach(var oldMethod in old.Methods)
                {
                    var m=copy.Methods.Single(x=>x.Name==oldMethod.Name);
                    m.Body=new Mono.Cecil.Cil.MethodBody(m){InitLocals=oldMethod.Body.InitLocals,MaxStackSize=oldMethod.Body.MaxStackSize};
                    var vars=new Dictionary<VariableDefinition,VariableDefinition>();
                    foreach(var v in oldMethod.Body.Variables){var n=new VariableDefinition(target.ImportReference(v.VariableType));vars[v]=n;m.Body.Variables.Add(n);}
                    var ins=new Dictionary<Instruction,Instruction>();
                    foreach(var i in oldMethod.Body.Instructions){var n=Instruction.Create(OpCodes.Nop);n.OpCode=i.OpCode;ins[i]=n;m.Body.Instructions.Add(n);}
                    foreach(var i in oldMethod.Body.Instructions)
                    {
                        object o=i.Operand;
                        if(o is Instruction)o=ins[(Instruction)o];
                        else if(o is Instruction[])o=((Instruction[])o).Select(x=>ins[x]).ToArray();
                        else if(o is VariableDefinition)o=vars[(VariableDefinition)o];
                        else if(o is ParameterDefinition)o=m.Parameters[((ParameterDefinition)o).Index];
                        else if(o is MethodReference)o=target.ImportReference((MethodReference)o);
                        else if(o is FieldReference)o=target.ImportReference((FieldReference)o);
                        else if(o is TypeReference)o=target.ImportReference((TypeReference)o);
                        ins[i].Operand=o;
                    }
                    foreach(var h in oldMethod.Body.ExceptionHandlers)
                        m.Body.ExceptionHandlers.Add(new ExceptionHandler(h.HandlerType){TryStart=ins[h.TryStart],TryEnd=h.TryEnd==null?null:ins[h.TryEnd],HandlerStart=ins[h.HandlerStart],HandlerEnd=h.HandlerEnd==null?null:ins[h.HandlerEnd],FilterStart=h.FilterStart==null?null:ins[h.FilterStart],CatchType=h.CatchType==null?null:target.ImportReference(h.CatchType)});
                }
                Action<TypeReference> map=null;
                map=t=>{
                    if(t==null || t is GenericParameter || t is TypeDefinition)return;
                    var g=t as GenericInstanceType;if(g!=null)foreach(var a in g.GenericArguments)map(a);
                    var s=t as TypeSpecification;if(s!=null){map(s.ElementType);return;}
                    if(t.DeclaringType!=null)map(t.DeclaringType);
                    IMetadataScope scope;if(known.TryGetValue(t.FullName,out scope))t.Scope=scope;
                    else Require(t.Scope.Name!=resource,"Unknown injected type "+t.FullName);
                };
                foreach(var f in copy.Fields)map(f.FieldType);
                foreach(var m in copy.Methods)
                {
                    map(m.ReturnType);foreach(var p in m.Parameters)map(p.ParameterType);foreach(var v in m.Body.Variables)map(v.VariableType);
                    foreach(var i in m.Body.Instructions)
                    {
                        var mr=i.Operand as MethodReference;if(mr!=null){map(mr.DeclaringType);map(mr.ReturnType);foreach(var p in mr.Parameters)map(p.ParameterType);}
                        var fr=i.Operand as FieldReference;if(fr!=null){map(fr.DeclaringType);map(fr.FieldType);}
                        if(i.Operand is TypeReference)map((TypeReference)i.Operand);
                    }
                }
                foreach(var reference in target.AssemblyReferences.Where(r=>r.Name==resource).ToArray())target.AssemblyReferences.Remove(reference);
                return copy;
            }
        }

}}
