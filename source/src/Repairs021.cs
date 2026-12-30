using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ValCoopCompatibility
{
    internal static class Repairs021
    {
        internal static void SideLoader(ModuleDefinition module)
        {
            if(module.Types.Any(t=>t.FullName=="AetherialInjected.Dialogue021"))return;
            var helper=InMemoryHelpers.Copy(module,"AetherialInjected.Dialogue021");
            var apply=module.Types.Single(t=>t.FullName=="SideLoader.SL_CharacterTrainer").Methods.Single(m=>m.Name=="ApplyToCharacter");
            var call=apply.Body.Instructions.Single(i=>i.Operand is MethodReference&&((MethodReference)i.Operand).FullName=="NodeCanvas.Framework.Connection AetherialInjected.Support::ConnectTrainer(NodeCanvas.Framework.Graph,NodeCanvas.Framework.Node,NodeCanvas.Framework.Node,System.Int32,System.Int32,SideLoader.SL_SkillTree)");
            call.Operand=helper.Methods.Single(m=>m.Name=="ConnectTrainer");
        }
        internal static void BankDialogue(ModuleDefinition module)
        {
            var bank = module.Types.Single(t => t.FullName == "BankOfAurai.BankDialogue");
            var attach = bank.Methods.Single(m => m.Name == "Attach");
            var create = attach.Body.Instructions.Single(i => i.Operand is GenericInstanceMethod && ((GenericInstanceMethod)i.Operand).Name == "AddComponent" && ((GenericInstanceMethod)i.Operand).GenericArguments[0].FullName == "NodeCanvas.DialogueTrees.DialogueTreeController");
            var controller = ((GenericInstanceMethod)create.Operand).GenericArguments[0].Resolve();
            var game = controller.Module;
            var owner = game.Types.Single(t => t.FullName == "NodeCanvas.Framework.GraphOwner");
            var enable = owner.Fields.Single(f => f.Name == "enableAction");
            var nothing = enable.FieldType.Resolve().Fields.Single(f => f.Name == "DoNothing");
            AssemblyRepairs.Require(enable.IsPublic && Convert.ToInt32(nothing.Constant) == 1, "Unexpected controller enable action");
            AssemblyRepairs.Require(create.Next.OpCode == OpCodes.Stloc_1, "Unexpected bank controller setup");
            var il = attach.Body.GetILProcessor();
            var cursor = create;
            foreach (var i in new[] { Instruction.Create(OpCodes.Dup), Instruction.Create(OpCodes.Ldc_I4_1), Instruction.Create(OpCodes.Stfld, module.ImportReference(enable)) })
            { il.InsertAfter(cursor, i); cursor = i; }
            AssemblyRepairs.WidenBranches(attach);

            // This fresh graph uses a local blackboard. Declare the player's
            // slot now; the game's dialogue panel supplies its value on use.
            var build = bank.Methods.Single(m => m.Name == "BuildGraph");
            var graph = game.Types.Single(t => t.FullName == "NodeCanvas.Framework.Graph");
            var local = graph.Methods.Single(m => m.Name == "get_localBlackboard");
            var board = local.ReturnType.Resolve();
            var add = board.Methods.Single(m => m.Name == "AddVariable" && !m.HasGenericParameters && m.Parameters.Count == 2 && m.Parameters[1].ParameterType.FullName == "System.Type");
            AssemblyRepairs.Require(local.IsPublic && add.IsPublic, "Blackboard API is not public");
            // Reuse the bank's own mscorlib reference so the result is independent of the patcher's host runtime.
            var character = game.Types.Single(t => t.FullName == "Character");
            il = build.Body.GetILProcessor(); var first = build.Body.Instructions[0];
            foreach (var i in new[] {
                Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Call, module.ImportReference(local)),
                Instruction.Create(OpCodes.Ldstr, "gInstigator"), Instruction.Create(OpCodes.Ldtoken, module.ImportReference(character)),
                Instruction.Create(OpCodes.Call, module.GetMemberReferences().OfType<MethodReference>().Single(m =>
                    m.FullName == "System.Type System.Type::GetTypeFromHandle(System.RuntimeTypeHandle)" &&
                    m.DeclaringType.Scope.Name == "mscorlib")),
                Instruction.Create(OpCodes.Callvirt, module.ImportReference(add)), Instruction.Create(OpCodes.Pop)
            }) il.InsertBefore(first, i);
            AssemblyRepairs.WidenBranches(build);

            // Auto-start is disabled, so first-use stop/restart and immediate
            // retry are no longer needed. Leave one request to the game's UI.
            var talk = module.Types.Single(t => t.FullName == "BankOfAurai.BankTalkInteraction").Methods.Single(m => m.Name == "OnActivate");
            var starts = talk.Body.Instructions.Where(i => i.Operand is MethodReference && ((MethodReference)i.Operand).DeclaringType.FullName == "DialogueStarter" && ((MethodReference)i.Operand).Name == "StartDialogue").ToArray();
            AssemblyRepairs.Require(starts.Length == 3, "Unexpected bank conversation sequence");
            var skip = starts[0].Next;
            var bark = talk.Body.Instructions.Single(i => i.Operand is MethodReference && ((MethodReference)i.Operand).FullName == "System.Void BankOfAurai.BankAudio::PlayGreetingBark(UnityEngine.GameObject,Character)");
            var resume = bark.Previous.Previous.Previous;
            AssemblyRepairs.Require(resume.OpCode == OpCodes.Ldarg_0 && skip.Next.OpCode == OpCodes.Ldfld && ((FieldReference)skip.Next.Operand).Name == "m_warmed", "Unexpected bank restart boundary");
            for (var i = skip; i != resume; i = i.Next) { i.OpCode = OpCodes.Nop; i.Operand = null; }
            skip.OpCode = OpCodes.Br; skip.Operand = resume;
            AssemblyRepairs.WidenBranches(talk);
        }

        internal static void BankPlacement(ModuleDefinition module)
        {
            var plugin = module.Types.Single(t => t.FullName == "BankOfAurai.BankOfAuraiPlugin");
            var init = plugin.Methods.Single(m => m.Name == "Init");
            var binding = init.Body.Instructions.Single(i => i.OpCode == OpCodes.Stsfld && ((FieldReference)i.Operand).Name == "PlacementKey");
            var start = binding;
            for (int i = 0; i < 9; ++i) start = start.Previous;
            AssemblyRepairs.Require(start.OpCode == OpCodes.Ldarg_0 && start.Next.Next.Next.Operand as string == "PlaceBankSpotKey", "Unexpected banker placement config binding");
            ClearInstructions(start, binding.Next);

            var update = plugin.Methods.Single(m => m.Name == "Update");
            var shortcut = update.Body.Instructions.Single(i => i.OpCode == OpCodes.Ldsfld && ((FieldReference)i.Operand).Name == "PlacementKey");
            var exit = shortcut.Next.Next.Next.Next.Next.Operand as Instruction;
            AssemblyRepairs.Require(exit != null && exit.OpCode == OpCodes.Leave, "Unexpected banker placement hotkey branch");
            ClearInstructions(shortcut, exit);
            shortcut.OpCode = OpCodes.Br;
            shortcut.Operand = exit;

            var spots = module.Types.Single(t => t.FullName == "BankOfAurai.BankSpots");
            var load = spots.Methods.Single(m => m.Name == "Load");
            var dictionary = spots.Fields.Single(f => f.Name == "s_spots");
            var clear = load.Body.Instructions.Single(i => i.Operand is MethodReference && ((MethodReference)i.Operand).Name == "Clear");
            var clearMethod = (MethodReference)clear.Operand;
            var defaults = spots.Methods.Single(m => m.Name == "ApplyDefaults");
            load.Body = new Mono.Cecil.Cil.MethodBody(load);
            var il = load.Body.GetILProcessor();
            il.Emit(OpCodes.Ldsfld, dictionary);
            il.Emit(OpCodes.Callvirt, clearMethod);
            il.Emit(OpCodes.Call, defaults);
            il.Emit(OpCodes.Ret);

            // An old spot file can contain shortcuts placed in dungeons. Leave the file on disk
            // and use the author's town locations. Deposit and withdrawal data use a separate ledger.
            var copyLook = module.Types.Single(t => t.FullName == "BankOfAurai.BankBody").Methods.Single(m => m.Name == "CopyNearestLook");
            var hint = copyLook.Body.Instructions.Single(i => i.Operand as string == "No bank spot in this scene yet (F6 to place one).");
            hint.Operand = "No bank branch in this area.";
        }

        private static void ClearInstructions(Instruction start, Instruction end)
        {
            for (var i = start; i != end; i = i.Next)
            {
                i.OpCode = OpCodes.Nop;
                i.Operand = null;
            }
        }
    }
}
