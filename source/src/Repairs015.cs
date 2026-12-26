using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
namespace ValCoopCompatibility
{
    public static class Repairs015
    {
        static void Require(bool value,string message){AssemblyRepairs.Require(value,message);}
        public static void SideLoader(ModuleDefinition module)
        {
            if(module.Types.Any(t=>t.FullName=="AetherialInjected.Chef015"))return;
            var helper=TemplateInjector015.Inject(module,"AetherialInjected.Chef015").Methods.Single(m=>m.Name=="Texture");
            var method=module.Types.Single(t=>t.FullName=="SideLoader.SL_SkillTree").Methods.Single(m=>m.Name=="CreateSchool");
            var site=method.Body.Instructions.Single(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name=="TryGetValue");
            method.Body.GetILProcessor().InsertBefore(site,Instruction.Create(OpCodes.Ldarg_0));site.OpCode=OpCodes.Call;site.Operand=helper;
            AssemblyRepairs.WidenBranches(method);
            OptionalRunicImbues(module);
        }
        static void OptionalRunicImbues(ModuleDefinition module)
        {
            var type=module.Types.Single(t=>t.FullName=="SideLoader.SL_RunicBlade");
            var method=type.Methods.Single(m=>m.Name=="ApplyToComponent");var il=method.Body.GetILProcessor();
            var lookups=method.Body.Instructions.Where(i=>i.Operand is FieldReference && i.OpCode==OpCodes.Ldfld && ((FieldReference)i.Operand).Name.Contains("ImbueID")).ToArray();
            Require(lookups.Length==2,"Expected both runic imbue lookups");
            foreach(var lookup in lookups)
            {
                var start=lookup.Previous.Previous;
                Require(start.OpCode==OpCodes.Call && ((MethodReference)start.Operand).Name=="get_Instance","Unexpected runic lookup stack");
                var assign=method.Body.Instructions.SkipWhile(i=>i!=lookup).First(i=>i.OpCode==OpCodes.Stfld);
                var next=assign.Next.Next.Operand as Instruction;
                Require(next!=null,"Missing runic continuation");
                // -1 explicitly means no prefix imbue. Clear inherited data and
                // continue, while every other unresolved ID keeps its warning.
                var block=new[]{Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldfld,(FieldReference)lookup.Operand),Instruction.Create(OpCodes.Ldc_I4_M1),Instruction.Create(OpCodes.Bne_Un,start),Instruction.Create(OpCodes.Ldloc_0),Instruction.Create(OpCodes.Ldnull),Instruction.Create(OpCodes.Stfld,(FieldReference)assign.Operand),Instruction.Create(OpCodes.Br,next)};
                // Other branches to this lookup must enter the new guard too.
                foreach(var instruction in method.Body.Instructions)if(instruction.Operand==start)instruction.Operand=block[0];
                foreach(var instruction in block)il.InsertBefore(start,instruction);
            }
            AssemblyRepairs.WidenBranches(method);
        }
        public static void Viewer(ModuleDefinition module)
        {
            var support=TemplateInjector015.Inject(module,"AetherialInjected.Viewer015");
            var helper=support.Methods.Single(m=>m.Name=="StatusName");int changed=0;
            foreach(var type in module.Types.Where(t=>t.Name=="ItemEnchantmentInformationHelper" || t.Name=="EnchantmentInformationHelper"))
            {
                var method=type.Methods.Single(m=>m.Name=="GetAddStatusEffectsDescription");
                foreach(var site in method.Body.Instructions.Where(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name=="get_StatusName").ToArray())
                {
                    Require(site.Previous.OpCode==OpCodes.Ldfld && ((FieldReference)site.Previous.Operand).FullName=="StatusEffect AddStatusEffect::Status","Unexpected status name access");
                    site.Previous.OpCode=OpCodes.Nop;site.Previous.Operand=null;site.OpCode=OpCodes.Call;site.Operand=helper;changed++;
                }
                AssemblyRepairs.WidenBranches(method);
            }
            Require(changed==6,"Expected six enchantment status descriptions");
            var build=module.Types.Single(t=>t.Name=="ItemEnchantmentInformationHelper").Methods.Single(m=>m.Name=="BuildDescriptions");
            var message=build.Body.Instructions.Single(i=>i.Operand is MethodReference && ((MethodReference)i.Operand).Name=="get_Message");
            build.Body.GetILProcessor().InsertBefore(message,Instruction.Create(OpCodes.Ldarg_1));build.Body.GetILProcessor().InsertBefore(message,Instruction.Create(OpCodes.Ldarg_0));
            message.OpCode=OpCodes.Call;message.Operand=support.Methods.Single(m=>m.Name=="Error");AssemblyRepairs.WidenBranches(build);
        }
        public static void DeferredRunicVisuals(ModuleDefinition module)
        {
            var type=module.Types.Single(t=>t.Methods.Any(m=>m.Name=="TryRefreshCapturedTextureState"));
            Require(type.Methods.Any(m=>m.Name=="PreloadRunicBladeMaterialWhenReady"),"Expected existing deferred visual loader");
            var awake=type.Methods.Single(m=>m.Name=="Awake");int count=0;
            foreach(var call in awake.Body.Instructions.Where(i=>i.Operand is MethodReference && new[]{"TryRefreshCapturedTextureState","TryRefreshRunicBladeSourceMaterial"}.Contains(((MethodReference)i.Operand).Name)).ToArray())
            {
                var method=(MethodReference)call.Operand;var cursor=call.Previous;
                if(method.Parameters.Count==1){Require(cursor.OpCode==OpCodes.Ldc_I4_0,"Unexpected eager visual argument");cursor.OpCode=OpCodes.Nop;cursor.Operand=null;cursor=cursor.Previous;}
                Require(cursor.OpCode==OpCodes.Ldarg_0,"Unexpected eager visual receiver");cursor.OpCode=OpCodes.Nop;cursor.Operand=null;call.OpCode=OpCodes.Nop;call.Operand=null;count++;
            }
            Require(count==2,"Expected two eager visual probes");
        }
        public static void EffectName(ModuleDefinition module,string methodName)
        {
            var type=module.Types.Single(t=>t.Name=="EffectInitializer");var method=type.Methods.Single(m=>m.Name==methodName);
            var ctor=method.Body.Instructions.Single(i=>i.OpCode==OpCodes.Newobj && ((MethodReference)i.Operand).DeclaringType.FullName=="SideLoader.SL_EffectTransform");
            Require(!method.Body.Instructions.Any(i=>i.OpCode==OpCodes.Stfld && ((FieldReference)i.Operand).Name=="TransformName"),"Effect name already supplied");
            var field=new FieldReference("TransformName",module.TypeSystem.String,((MethodReference)ctor.Operand).DeclaringType);
            var il=method.Body.GetILProcessor();var dup=Instruction.Create(OpCodes.Dup);var name=Instruction.Create(OpCodes.Ldstr,"Normal");
            il.InsertAfter(ctor,dup);il.InsertAfter(dup,name);il.InsertAfter(name,Instruction.Create(OpCodes.Stfld,field));AssemblyRepairs.WidenBranches(method);
        }
    }
}
