using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ValCoopCompatibility
{
    public static class Repairs014
    {
        public static void SideLoader(ModuleDefinition module)
        {
            OptionalShadowRecipes(module);
            LateApplyContext(module);
        }

        static void OptionalShadowRecipes(ModuleDefinition module)
        {
            var type=module.Types.Single(t=>t.FullName=="SideLoader.SL_Recipe");
            if(type.Methods.Any(m=>m.Name=="Aetherial_OptionalRecipeReady"))return;
            var apply=type.Methods.Single(m=>m.Name=="Internal_ApplyRecipe");
            var uid=type.Fields.Single(f=>f.Name=="UID");
            var refs=apply.Body.Instructions.Select(i=>i.Operand as MethodReference).Where(m=>m!=null).ToArray();
            var manager=refs.First(m=>m.DeclaringType.FullName=="ResourcesPrefabManager" && m.Name=="get_Instance");
            var item=refs.First(m=>m.Name=="GetItemPrefab" && m.Parameters[0].ParameterType.FullName=="System.Int32");
            var unity=module.GetMemberReferences().OfType<MethodReference>().First(m=>m.DeclaringType.FullName=="UnityEngine.Object" && m.Name=="op_Implicit");
            var log=refs.First(m=>m.DeclaringType.FullName=="SideLoader.SL" && m.Name=="Log");
            var helper=new MethodDefinition("Aetherial_OptionalRecipeReady",MethodAttributes.Private,module.TypeSystem.Boolean);
            type.Methods.Add(helper);var il=helper.Body.GetILProcessor();
            var inspect=Instruction.Create(OpCodes.Call,manager);var yes=Instruction.Create(OpCodes.Ldc_I4_1);var no=Instruction.Create(OpCodes.Ldstr,"Aetherial Endeavors: optional Shadow conversion skipped because its required items are not installed.");
            foreach(var name in new[]{"!Shadow-daggerTOknife-custom Recipe","!Shadow-knifeTOdagger-custom Recipe"})
            {
                il.Emit(OpCodes.Ldarg_0);il.Emit(OpCodes.Ldfld,uid);il.Emit(OpCodes.Ldstr,name);
                il.Emit(OpCodes.Call,module.ImportReference(typeof(string).GetMethod("op_Equality",new[]{typeof(string),typeof(string)})));
                il.Emit(OpCodes.Brtrue,inspect);
            }
            il.Emit(OpCodes.Br,yes);
            il.Append(inspect);il.Emit(OpCodes.Ldc_I4,-23076);il.Emit(OpCodes.Callvirt,item);il.Emit(OpCodes.Call,unity);il.Emit(OpCodes.Brfalse,no);
            il.Emit(OpCodes.Call,manager);il.Emit(OpCodes.Ldc_I4,-23848);il.Emit(OpCodes.Callvirt,item);il.Emit(OpCodes.Call,unity);il.Emit(OpCodes.Brfalse,no);
            il.Append(yes);il.Emit(OpCodes.Ret);
            il.Append(no);il.Emit(OpCodes.Call,log);il.Emit(OpCodes.Ldc_I4_0);il.Emit(OpCodes.Ret);
            // Insert before the original try block. The original recipe validation
            // and error reporting remain intact for every other recipe.
            var first=apply.Body.Instructions[0];var processor=apply.Body.GetILProcessor();
            foreach(var i in new[]{Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Call,helper),Instruction.Create(OpCodes.Brtrue,first),Instruction.Create(OpCodes.Ret)})processor.InsertBefore(first,i);
            AssemblyRepairs.WidenBranches(apply);
        }

        static void LateApplyContext(ModuleDefinition module)
        {
            var type=module.Types.Single(t=>t.FullName=="SideLoader.SLPacks.SLPackManager");
            if(type.Methods.Any(m=>m.Name=="Aetherial_LateApplyContext"))return;
            var method=type.Methods.Single(m=>m.Name=="InvokeLateApplyListener");
            var status=module.Types.Single(t=>t.FullName=="SideLoader.SL_StatusEffect");
            var helper=new MethodDefinition("Aetherial_LateApplyContext",MethodAttributes.Private|MethodAttributes.Static,module.TypeSystem.String);
            helper.Parameters.Add(new ParameterDefinition("listener",ParameterAttributes.None,method.Parameters[0].ParameterType));
            helper.Body.InitLocals=true;var local=new VariableDefinition(status);helper.Body.Variables.Add(local);type.Methods.Add(helper);
            var il=helper.Body.GetILProcessor();var fallback=Instruction.Create(OpCodes.Ldstr,"Exception invoking OnLateApply listener!");
            il.Emit(OpCodes.Ldarg_0);il.Emit(OpCodes.Brfalse,fallback);
            il.Emit(OpCodes.Ldarg_0);il.Emit(OpCodes.Callvirt,module.ImportReference(typeof(Delegate).GetProperty("Target").GetGetMethod()));
            il.Emit(OpCodes.Isinst,status);il.Emit(OpCodes.Stloc,local);il.Emit(OpCodes.Ldloc,local);il.Emit(OpCodes.Brfalse,fallback);
            il.Emit(OpCodes.Ldc_I4,6);il.Emit(OpCodes.Newarr,module.TypeSystem.String);
            string[] text={"Exception applying status '",null,"', source '",null,"', family: ",null};
            string[] fields={null,"StatusIdentifier",null,"TargetStatusIdentifier",null,"ReferenceFamilyUID"};
            for(int i=0;i<text.Length;i++)
            {
                il.Emit(OpCodes.Dup);il.Emit(OpCodes.Ldc_I4,i);
                if(text[i]!=null)il.Emit(OpCodes.Ldstr,text[i]);
                else{il.Emit(OpCodes.Ldloc,local);il.Emit(OpCodes.Ldfld,status.Fields.Single(f=>f.Name==fields[i]));}
                il.Emit(OpCodes.Stelem_Ref);
            }
            il.Emit(OpCodes.Call,module.ImportReference(typeof(string).GetMethod("Concat",new[]{typeof(string[])})));il.Emit(OpCodes.Ret);
            il.Append(fallback);il.Emit(OpCodes.Ret);
            var site=method.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldstr && (string)i.Operand=="Exception invoking OnLateApply listener!");
            site.OpCode=OpCodes.Ldarg_0;site.Operand=null;method.Body.GetILProcessor().InsertAfter(site,Instruction.Create(OpCodes.Call,helper));
            AssemblyRepairs.WidenBranches(method);
        }
    }
}
