using System;using System.Linq;using Mono.Cecil;using Mono.Cecil.Cil;
namespace ValCoopCompatibility {
 public static class Repairs019 {
  public static void SideLoader(ModuleDefinition module) {
   if(module.Types.Any(t=>t.FullName=="AetherialInjected.Loader019"))return;
   var helper=TemplateInjector016.Inject(module,"AetherialInjected.Loader019","Template019");
   var method=module.Types.Single(t=>t.FullName=="SideLoader.SL_Item").Methods.Single(m=>m.Name=="GetTexturesFromFolder");
   var hook=method.Body.Instructions.Single(i=>i.Operand is MethodReference&&((MethodReference)i.Operand).DeclaringType.FullName=="AetherialInjected.Loader016"&&((MethodReference)i.Operand).Name=="TextureFiles");
   hook.Operand=helper.Methods.Single(m=>m.Name=="TextureFiles");
  }
  public static void BaseDamage(ModuleDefinition module) {
   var outer=module.Types.Single(t=>t.FullName=="BaseDamageModifiers.BaseDamageModifiers");
   var weapon=module.GetTypeReferences().First(t=>t.FullName=="Weapon");
   var ancestor=weapon.Resolve();
   while(ancestor.FullName!="UnityEngine.Object")ancestor=ancestor.BaseType.Resolve();
   var unity=module.ImportReference(ancestor);
   var alive=new MethodReference("op_Implicit",module.TypeSystem.Boolean,unity){HasThis=false};alive.Parameters.Add(new ParameterDefinition(unity));
   foreach(string name in new[]{"WeaponStats_GetAttackDamage","WeaponStats_GetAttackImpact"}) {
    var method=outer.NestedTypes.Single(t=>t.Name==name).Methods.Single(m=>m.Name=="Postfix");
    AssemblyRepairs.Require(method.Parameters.Count==4&&method.Parameters[3].ParameterType.FullName=="Item"&&method.ReturnType.FullName=="System.Void","Unexpected base-damage postfix signature");
    var start=method.Body.Instructions[0];var il=method.Body.GetILProcessor();
    // Preview stats may not have received OnInit(Item). In that state the
    // game's original stat result is valid, but there is no weapon to modify.
    // Never dereference a missing/destroyed item or alter a normal weapon path.
    foreach(var i in new[]{Instruction.Create(OpCodes.Ldarg_3),Instruction.Create(OpCodes.Isinst,weapon),Instruction.Create(OpCodes.Call,alive),Instruction.Create(OpCodes.Brtrue,start),Instruction.Create(OpCodes.Ret)})il.InsertBefore(start,i);
    AssemblyRepairs.WidenBranches(method);
   }
  }
 }
}
