using System;using System.Linq;using Mono.Cecil;using Mono.Cecil.Cil;
namespace ValCoopCompatibility
{
 public static class Repairs016
 {
  static void Require(bool value,string message){AssemblyRepairs.Require(value,message);}
  public static void MartialOwner(ModuleDefinition module)
  {
   var type=module.Types.Single(t=>t.FullName=="MartialArtist.BastardBehaviour");var method=type.Methods.Single(m=>m.Name=="Eligible");
   var owner=(MethodReference)method.Body.Instructions.First(i=>i.Operand is MethodReference&&((MethodReference)i.Operand).Name=="get_OwnerCharacter").Operand;
   var unityObject=module.GetTypeReferences().First(t=>t.FullName=="UnityEngine.Object");
   var unity=new MethodReference("op_Implicit",module.TypeSystem.Boolean,unityObject){HasThis=false};unity.Parameters.Add(new ParameterDefinition(unityObject));
   var first=method.Body.Instructions[0];var no=Instruction.Create(OpCodes.Ldc_I4_0);var il=method.Body.GetILProcessor();
   foreach(var instruction in new[]{Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Call,unity),Instruction.Create(OpCodes.Brfalse,no),Instruction.Create(OpCodes.Ldarg_1),Instruction.Create(OpCodes.Callvirt,owner),Instruction.Create(OpCodes.Call,unity),Instruction.Create(OpCodes.Brtrue,first),no,Instruction.Create(OpCodes.Ret)})il.InsertBefore(first,instruction);
   AssemblyRepairs.WidenBranches(method);
  }
  public static void Bank(ModuleDefinition module)
  {
   var helper=TemplateInjector016.Inject(module,"AetherialInjected.Bank016","BankTemplate016").Methods.Single(m=>m.Name=="AddCollision");
   var method=module.Types.Single(t=>t.FullName=="BankOfAurai.BankBody").Methods.Single(m=>m.Name=="AttachCloneGO");
   var store=method.Body.Instructions.Single(i=>i.OpCode==OpCodes.Stsfld&&((FieldReference)i.Operand).Name=="s_currentBody"&&i.Previous.OpCode==OpCodes.Ldloc_0);
   var il=method.Body.GetILProcessor();var source=Instruction.Create(OpCodes.Ldarg_0);var clone=Instruction.Create(OpCodes.Ldloc_0);
   il.InsertAfter(store,source);il.InsertAfter(source,clone);il.InsertAfter(clone,Instruction.Create(OpCodes.Call,helper));AssemblyRepairs.WidenBranches(method);
  }
  public static void FlameTag(ModuleDefinition module)
  {
   var method=module.Types.Single(t=>t.FullName=="CrusadersEquipment.FlameOfAnor").Methods.Single(m=>m.Name=="MakeEnchant");
   var name=method.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldstr&&(string)i.Operand=="StaffOffHand");
   var call=method.Body.Instructions.First(i=>i.Operand is MethodReference&&((MethodReference)i.Operand).Name=="GetOrMakeTag");
   Require(call.Next.OpCode==OpCodes.Ldfld&&((FieldReference)call.Next.Operand).Name=="TagName","Unexpected existing tag helper");
   var il=method.Body.GetILProcessor();var make=Instruction.Create(OpCodes.Call,(MethodReference)call.Operand);il.InsertAfter(name,make);il.InsertAfter(make,Instruction.Create(OpCodes.Ldfld,(FieldReference)call.Next.Operand));AssemblyRepairs.WidenBranches(method);
  }
  public static void SideLoader(ModuleDefinition module)
  {
   if(module.Types.Any(t=>t.FullName=="AetherialInjected.Loader016"))return;
   var chef=module.Types.Single(t=>t.FullName=="AetherialInjected.Chef015").Methods.Single(m=>m.Name=="Texture");int changes=0;
   foreach(var i in chef.Body.Instructions.Where(i=>i.OpCode==OpCodes.Ldstr))
   {
    if((string)i.Operand=="Blackrose-Blackrose_Cooking_Master"){i.Operand="blackrose_cooking_master";changes++;}
    if((string)i.Operand=="stormcancer-Cooking_Master"){i.Operand="cooking_master";changes++;}
   }
   Require(changes==2,"Expected the two old chef pack names");
   var support=TemplateInjector016.Inject(module,"AetherialInjected.Loader016","Template016");
   var method=module.Types.Single(t=>t.FullName=="SideLoader.Serializer").Methods.Single(m=>m.Name=="GetGameType");
   var sub=method.Body.Instructions.Single(i=>i.Operand is MethodReference&&((MethodReference)i.Operand).Name=="Substring");
   var start=sub;for(int n=0;n<8;n++)start=start.Previous;
   Require(start.OpCode==OpCodes.Ldarg_0&&start.Next.Operand is MethodReference&&((MethodReference)start.Next.Operand).Name=="get_Name","Unexpected type-name slicing");
   var current=start.Next;current.OpCode=OpCodes.Call;current.Operand=support.Methods.Single(m=>m.Name=="GameTypeName");
   while(current!=sub){current=current.Next;current.OpCode=OpCodes.Nop;current.Operand=null;}
   AssemblyRepairs.WidenBranches(method);
   var textures=module.Types.Single(t=>t.FullName=="SideLoader.SL_Item").Methods.Single(m=>m.Name=="GetTexturesFromFolder");
   var files=textures.Body.Instructions.Single(i=>i.Operand is MethodReference&&((MethodReference)i.Operand).Name=="GetFiles");files.OpCode=OpCodes.Call;files.Operand=support.Methods.Single(m=>m.Name=="TextureFiles");
   var tags=module.Types.Single(t=>t.FullName=="SideLoader.CustomTags").Methods.Single(m=>m.Name=="GetTag");
   var field=tags.Body.Instructions.First(i=>i.OpCode==OpCodes.Ldfld&&((FieldReference)i.Operand).Name=="TagName"&&((FieldReference)i.Operand).DeclaringType.FullName=="Tag");
   var missing=tags.Body.Instructions.SkipWhile(i=>i!=field).First(i=>i.OpCode==OpCodes.Brfalse_S||i.OpCode==OpCodes.Brfalse).Operand as Instruction;
   Require(missing.OpCode==OpCodes.Nop,"Unexpected missing-tag branch");
   var next=missing.Next;var tag=new VariableDefinition(((FieldReference)field.Operand).DeclaringType);tags.Body.Variables.Add(tag);tags.Body.InitLocals=true;
   var il=tags.Body.GetILProcessor();var cursor=missing;
   foreach(var i in new[]{Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldloca,tag),Instruction.Create(OpCodes.Call,support.Methods.Single(m=>m.Name=="CrossbowTag")),Instruction.Create(OpCodes.Brfalse,next),Instruction.Create(OpCodes.Ldloc,tag),Instruction.Create(OpCodes.Ret)}){il.InsertAfter(cursor,i);cursor=i;}
   AssemblyRepairs.WidenBranches(tags);
  }
 }
}
