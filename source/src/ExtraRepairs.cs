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

        public static void SideLoader(ModuleDefinition module)
        {
            if(module.Types.Any(t=>t.FullName=="AetherialInjected.Support")) { FullExceptions(module); RandomStatusSettings(module); Repairs014.SideLoader(module); Repairs015.SideLoader(module); Repairs016.SideLoader(module); Repairs017.SideLoader(module); Repairs019.SideLoader(module); Repairs021.SideLoader(module); return; }
            var support=InMemoryHelpers.Copy(module,"AetherialInjected.Support");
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
