using System;using System.Linq;using Mono.Cecil;using Mono.Cecil.Cil;
namespace ValCoopCompatibility
{
 public static class Repairs017
 {
  public static void SideLoader(ModuleDefinition module)
  {
   if(module.Types.Any(t=>t.FullName=="AetherialInjected.Loader017"))return;
   var helper=TemplateInjector016.Inject(module,"AetherialInjected.Loader017","Template017");
   var load=module.Types.Single(t=>t.FullName=="SideLoader.SLPacks.Categories.AssetBundleCategory").Methods.Single(m=>m.Name=="LoadContent");
   var call=load.Body.Instructions.Single(i=>i.Operand is MethodReference&&((MethodReference)i.Operand).Name=="LoadAssetBundle");
   call.OpCode=OpCodes.Call;call.Operand=helper.Methods.Single(m=>m.Name=="Bundle");
   var probe=module.Types.Single(t=>t.FullName=="SideLoader.SL_StatusEffect").Methods.Single(m=>m.Name=="Internal_DoesTargetExist");
   call=probe.Body.Instructions.Single(i=>i.Operand is MethodReference&&((MethodReference)i.Operand).Name=="GetStatusEffectPrefab");
   call.OpCode=OpCodes.Call;call.Operand=helper.Methods.Single(m=>m.Name=="Probe");
   var tags=module.Types.Single(t=>t.FullName=="SideLoader.CustomTags").Methods.Single(m=>m.Name=="GetTag");
   var cross=tags.Body.Instructions.Single(i=>i.Operand is MethodReference&&((MethodReference)i.Operand).Name=="CrossbowTag");
   var branch=cross.Next;var missing=(Instruction)branch.Operand;var tag=tags.Body.Variables.Last();var il=tags.Body.GetILProcessor();
   var first=Instruction.Create(OpCodes.Ldarg_0);il.InsertBefore(missing,first);branch.Operand=first;
   foreach(var i in new[]{Instruction.Create(OpCodes.Ldloca,tag),Instruction.Create(OpCodes.Call,helper.Methods.Single(m=>m.Name=="DivineTag")),Instruction.Create(OpCodes.Brfalse,missing),Instruction.Create(OpCodes.Ldloc,tag),Instruction.Create(OpCodes.Ret)})il.InsertBefore(missing,i);
   AssemblyRepairs.WidenBranches(tags);
  }
 }
}
