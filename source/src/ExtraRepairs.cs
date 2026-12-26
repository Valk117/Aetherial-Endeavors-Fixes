using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ValCoopCompatibility
{
    public static class ExtraRepairs
    {
        static void Require(bool ok, string message) { AssemblyRepairs.Require(ok,message); }
        public static void VendavelAfterLoad(ModuleDefinition module)
        {
            var method=module.Types.Single(t=>t.FullName=="QuestsOfAurai.Vendavel.VendavelQuest").Methods.Single(m=>m.Name=="AfterLoad");
            var check=module.GetMemberReferences().OfType<MethodReference>().First(m=>m.DeclaringType.FullName=="UnityEngine.Object" && m.Name=="op_Implicit");
            var originals=method.Body.Instructions.ToArray();
            // Guard each reference as it is produced, before the original callback
            // dereferences it. A missing optional quest must not change quest state
            // or unsubscribe the callback: the player can acquire it later.
            foreach(var site in originals)
            {
                var call=site.Operand as MethodReference;
                bool unity=false, guard=false;
                if(site.OpCode==OpCodes.Ldsfld && ((FieldReference)site.Operand).DeclaringType.Name=="CharacterManager") {guard=true;unity=true;}
                if(call!=null && (call.Name=="GetWorldHostCharacter" || call.Name=="GetComponent")) {guard=true;unity=true;}
                if(call!=null && (call.Name=="get_Inventory" || call.Name=="get_QuestKnowledge")) guard=true;
                if(site.OpCode==OpCodes.Isinst && ((TypeReference)site.Operand).Name=="Quest") {guard=true;unity=true;}
                if(!guard)continue;
                var next=site.Next;var il=method.Body.GetILProcessor();var cursor=site;
                var block=new List<Instruction>{Instruction.Create(OpCodes.Dup)};
                if(unity)block.Add(Instruction.Create(OpCodes.Call,check));
                block.Add(Instruction.Create(OpCodes.Brtrue,next));
                block.Add(Instruction.Create(OpCodes.Pop));block.Add(Instruction.Create(OpCodes.Ret));
                foreach(var i in block){il.InsertAfter(cursor,i);cursor=i;}
            }
            AssemblyRepairs.WidenBranches(method);
        }

        public static void OptionalOverrides(ModuleDefinition module)
        {
            var outer=module.Types.Single(t=>t.FullName=="OutwardModsCommunicator.OMC");
            var method=outer.NestedTypes.Single(t=>t.Name=="ResourcesPrefabManager_Load").Methods.Single(m=>m.Name=="Postfix");
            var getPath=method.Body.Instructions.Single(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name=="GetPlayerOverrideLocation");
            var test=getPath.Next.Next.Next;
            Require(test.Operand is MethodReference && ((MethodReference)test.Operand).Name=="IsNullOrEmpty" && test.Next.OpCode==OpCodes.Brtrue_S,"Unexpected optional override check");
            // Only the automatic, optional player file gets an existence check.
            // Explicit paths and malformed/unreadable existing files keep their errors.
            test.Operand=module.ImportReference(typeof(File).GetMethod("Exists",new[]{typeof(string)}));
            test.Next.OpCode=OpCodes.Brfalse;
            AssemblyRepairs.WidenBranches(method);
        }
        public static void DragonIcon(ModuleDefinition module)
        {
            var owner=module.Types.Single(t=>t.FullName=="LastStand.LastStandEffect");
            var method=owner.Methods.Single(m=>m.Name=="OnPacksLoaded");
            var site=method.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldstr && (string)i.Operand=="LastStandEffect");
            site.Operand="SaintDE-DragonKnight";
        }

        public static void ExtendedEffects(ModuleDefinition module)
        {
            var type=module.Types.Single(t=>t.FullName=="SideLoader_ExtendedEffects.Containers.Triggers.TriggeredEffect`1");
            var method=type.Methods.Single(m=>m.Name=="ActivateLocally");
            var message=method.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldstr && (string)i.Operand=="Event already registered");
            Require(message.Previous.OpCode==OpCodes.Call && message.Next.OpCode==OpCodes.Callvirt,"Unexpected duplicate-registration branch");
            // The original already returns without registering twice. Remove only
            // the message in that no-op branch, leaving all event behaviour intact.
            foreach(var i in new[]{message.Previous,message,message.Next}) { i.OpCode=OpCodes.Nop;i.Operand=null; }
        }

        public static void NpcLoot(ModuleDefinition module)
        {
            var owner=module.Types.Single(t=>t.FullName=="JohBenjiNPCWeapons.JohBenjiNPCWeapons");
            var method=owner.Methods.Single(m=>m.Name=="SL_OnPacksLoaded");
            var keys=method.Body.Instructions.Single(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name=="get_Keys");
            var dictionary=((MethodReference)keys.Operand).DeclaringType;
            Require(dictionary is GenericInstanceType && dictionary.Name.StartsWith("Dictionary`"),"Unexpected loot dictionary type");
            var generic=typeof(Dictionary<,>);
            var constructor=generic.GetConstructors().Single(c=>c.GetParameters().Length==1 && c.GetParameters()[0].ParameterType.Name=="IDictionary`2");
            var imported=module.ImportReference(constructor);
            imported.DeclaringType=dictionary;
            // DTLoadByName returns the SAME dictionary. Enumerate a snapshot so
            // setting values in the original does not invalidate its enumerator.
            if (keys.Previous.OpCode!=OpCodes.Newobj) method.Body.GetILProcessor().InsertBefore(keys,Instruction.Create(OpCodes.Newobj,imported));
            AssemblyRepairs.WidenBranches(method);
            foreach (string name in new[]{"BloodSpearPatch","BloodSwordPatch"})
            {
                var patch=module.Types.Single(t=>t.Name==name).Methods.Single(m=>m.Name=="PatchItem");
                var site=patch.Body.Instructions.Single(i=>i.Operand is GenericInstanceMethod &&
                    ((GenericInstanceMethod)i.Operand).Name=="AddComponent" &&
                    ((GenericInstanceMethod)i.Operand).GenericArguments[0].Name=="ItemInteraction");
                var take=patch.Body.Variables.Single(v=>v.VariableType.Name=="InteractionTake");
                Require(site.Previous.OpCode==OpCodes.Ldloc_0,"Unexpected blood weapon interaction receiver");
                // Reuse the concrete pickup interaction already made by the mod.
                // ItemInteraction is abstract and can never be added in Unity.
                site.Previous.OpCode=OpCodes.Ldloc;site.Previous.Operand=take;
                site.OpCode=OpCodes.Nop;site.Operand=null;
            }
            var append=module.Types.Single(t=>t.Name=="DTAppend").Methods.Single(m=>m.Name=="Apply");
            var character=append.Body.Variables.Single(v=>v.VariableType.FullName=="Character");
            var dereference=append.Body.Instructions.First(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name=="get_gameObject");
            var next=append.Body.Instructions.Last(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name=="MoveNext");
            var nextLoad=next.Previous;
            var unityCheck=module.GetMemberReferences().OfType<MethodReference>().First(m=>m.DeclaringType.FullName=="UnityEngine.Object" && m.Name=="op_Implicit");
            var before=dereference.Previous;
            var processor=append.Body.GetILProcessor();
            processor.InsertBefore(before,Instruction.Create(OpCodes.Ldloc,character));
            processor.InsertBefore(before,Instruction.Create(OpCodes.Call,unityCheck));
            processor.InsertBefore(before,Instruction.Create(OpCodes.Brfalse,nextLoad));
            AssemblyRepairs.WidenBranches(append);
        }

        static IEnumerable<TypeDefinition> Types(IEnumerable<TypeDefinition> types)
        { foreach(var t in types) { yield return t;foreach(var n in Types(t.NestedTypes))yield return n; } }

        static TypeDefinition InjectSupport(ModuleDefinition target)
        {
            var known=target.GetTypeReferences().GroupBy(t=>t.FullName).ToDictionary(g=>g.Key,g=>g.First().Scope);
            foreach(var t in Types(target.Types))known[t.FullName]=target;
            using(var stream=typeof(ExtraRepairs).Assembly.GetManifestResourceStream("InjectionTemplate.dll"))
            using(var source=AssemblyDefinition.ReadAssembly(stream))
            {
                var old=source.MainModule.Types.Single(t=>t.FullName=="AetherialInjected.Support");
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
                    else Require(t.Scope.Name!="InjectionTemplate","Unknown injected type "+t.FullName);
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
                foreach(var reference in target.AssemblyReferences.Where(r=>r.Name=="InjectionTemplate").ToArray())target.AssemblyReferences.Remove(reference);
                return copy;
            }
        }

        public static void SideLoader(ModuleDefinition module)
        {
            if(module.Types.Any(t=>t.FullName=="AetherialInjected.Support")) { FullExceptions(module); RandomStatusSettings(module); Repairs014.SideLoader(module); Repairs015.SideLoader(module); Repairs016.SideLoader(module); Repairs017.SideLoader(module); Repairs019.SideLoader(module); Repairs021.SideLoader(module); return; }
            var support=InjectSupport(module);
            var manager=module.Types.Single(t=>t.FullName=="SideLoader.SLPacks.SLPackManager");
            var loader=manager.Methods.Single(m=>m.Name=="LoadBaseSLPacks");
            var directories=loader.Body.Instructions.First(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).FullName.Contains("System.IO.Directory::GetDirectories"));
            directories.Operand=support.Methods.Single(m=>m.Name=="PackDirectories");
            // AddSLPack constructs paths relative to the plugin root; GetFileName
            // would discard the parent of the newly recognized nested directory.
            var add=loader.Body.Instructions.First(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name.Contains("g__AddSLPack"));
            var basename=add.Previous.Previous;
            Require(basename.Operand is MethodReference && ((MethodReference)basename.Operand).Name=="GetFileName","Unexpected pack folder argument");
            basename.Operand=support.Methods.Single(m=>m.Name=="PackFolderName");

            var trainer=module.Types.Single(t=>t.FullName=="SideLoader.SL_CharacterTrainer");
            var apply=trainer.Methods.Single(m=>m.Name=="ApplyToCharacter");
            var connect=apply.Body.Instructions.Single(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name=="ConnectNodes");
            var tree=trainer.Fields.Single(f=>f.Name=="SkillTree");
            var il=apply.Body.GetILProcessor();il.InsertBefore(connect,Instruction.Create(OpCodes.Ldarg_0));il.InsertBefore(connect,Instruction.Create(OpCodes.Ldfld,tree));
            connect.OpCode=OpCodes.Call;connect.Operand=support.Methods.Single(m=>m.Name=="ConnectTrainer");
            AssemblyRepairs.WidenBranches(apply);
            var pack=module.Types.Single(t=>t.FullName=="SideLoader.SLPack");
            var bundle=pack.Methods.Single(m=>m.Name=="LoadAssetBundle");
            bundle.Body.Instructions.Single(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name=="LoadFromFile").Operand=support.Methods.Single(m=>m.Name=="LoadScrollBundle");
            var item=module.Types.Single(t=>t.FullName=="SideLoader.SL_Item");
            var materials=item.Methods.Single(m=>m.Name=="ApplyTexAndMats");
            var textureLookup=materials.Body.Instructions.Single(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name=="get_Item" &&
                ((MethodReference)i.Operand).DeclaringType.FullName=="System.Collections.Generic.Dictionary`2<System.String,System.Collections.Generic.List`1<UnityEngine.Texture2D>>");
            textureLookup.OpCode=OpCodes.Call;textureLookup.Operand=support.Methods.Single(m=>m.Name=="MaterialTextures");
            FullExceptions(module);
            RandomStatusSettings(module);
            Repairs014.SideLoader(module); Repairs015.SideLoader(module); Repairs016.SideLoader(module); Repairs017.SideLoader(module); Repairs019.SideLoader(module); Repairs021.SideLoader(module);
        }

        static void RandomStatusSettings(ModuleDefinition module)
        {
            var type=module.Types.Single(t=>t.FullName=="SideLoader.SL_AddStatusEffect");
            var method=type.Methods.Single(m=>m.Name=="ApplyToComponent");
            var random=module.Types.Single(t=>t.FullName=="SideLoader.SL_AddStatusEffectRandom");
            if(method.Body.Instructions.Any(i=>i.OpCode==OpCodes.Isinst && i.Operand is TypeReference && ((TypeReference)i.Operand).FullName==random.FullName))return;
            var status=type.Fields.Single(f=>f.Name=="StatusEffect");
            var common=method.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldfld && ((FieldReference)i.Operand).FullName.Contains("::NoDealer")).Previous.Previous;
            var variable=method.Body.Variables.Single(v=>v.VariableType.FullName=="AddStatusEffect");
            var start=method.Body.Instructions[0];var il=method.Body.GetILProcessor();
            foreach(var i in new[]{
                Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Isinst,random),Instruction.Create(OpCodes.Brfalse,start),
                Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldfld,status),
                Instruction.Create(OpCodes.Call,module.ImportReference(typeof(string).GetMethod("IsNullOrEmpty"))),Instruction.Create(OpCodes.Brfalse,start),
                Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Box,method.GenericParameters[0]),
                Instruction.Create(OpCodes.Isinst,variable.VariableType),Instruction.Create(OpCodes.Stloc,variable),Instruction.Create(OpCodes.Br,common)
            })il.InsertBefore(start,i);
            // Random effects use StatusIdentifiers, not the optional single
            // StatusEffect name. Still apply chance, target, level and dealer
            // settings. A real missing single-status reference keeps its warning.
            AssemblyRepairs.WidenBranches(method);
        }

        static void FullExceptions(ModuleDefinition module)
        {
            var type=module.Types.Single(t=>t.FullName=="SideLoader.SL");
            var method=type.Methods.Single(m=>m.Name=="LogInnerException");
            var warn=type.Methods.Single(m=>m.Name=="LogWarning" && m.Parameters[0].ParameterType.FullName=="System.String");
            method.Body=new Mono.Cecil.Cil.MethodBody(method);
            var il=method.Body.GetILProcessor();var end=Instruction.Create(OpCodes.Ret);
            il.Append(Instruction.Create(OpCodes.Ldarg_0));il.Append(Instruction.Create(OpCodes.Brfalse,end));
            il.Append(Instruction.Create(OpCodes.Ldarg_0));
            // ToString includes the stack and nested exceptions. The previous
            // implementation logged only type/message, obscuring callback causes.
            il.Append(Instruction.Create(OpCodes.Callvirt,module.ImportReference(typeof(Exception).GetMethod("ToString",Type.EmptyTypes))));
            il.Append(Instruction.Create(OpCodes.Call,warn));il.Append(end);
        }
    }
}
