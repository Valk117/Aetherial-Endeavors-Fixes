using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using uNature.Core.Threading;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class FoliageThreadRegistryRepair
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.FoliageThreadRegistry";
        static readonly Guid SupportedBuild = new Guid("b490486e-4e30-4f09-a4d3-4194c17394ea");

        internal static void Install(ManualLogSource log)
        {
            if (typeof(ThreadItem).Module.ModuleVersionId != SupportedBuild)
            {
                log.LogWarning("Foliage registry repair skipped for an unsupported game assembly.");
                return;
            }

            var harmony = new Harmony(Owner);
            try
            {
                harmony.Patch(AccessTools.DeclaredMethod(typeof(UNThreadManager), "OnEnable", Type.EmptyTypes),
                    transpiler: new HarmonyMethod(typeof(FoliageThreadRegistryRepair), "KeepRegistrations"));
                harmony.Patch(AccessTools.PropertyGetter(typeof(ThreadItem), "threadItems"),
                    transpiler: new HarmonyMethod(typeof(FoliageThreadRegistryRepair), "CreateRegistry") { priority = Priority.First });
                log.LogInfo("Foliage registry repair ready. Active foliage registers through its normal enable and disable callbacks.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Foliage registry repair could not be applied. " + error);
            }

            var lookup = new Harmony(Owner + ".ManagerLookup");
            try
            {
                lookup.Patch(AccessTools.PropertyGetter(typeof(UNThreadManager), "instance"),
                    transpiler: new HarmonyMethod(typeof(FoliageThreadRegistryRepair), "ReplaceManagerSearch") { priority = Priority.First });
                log.LogInfo("Foliage thread manager lookup repair ready.");
            }
            catch (Exception error)
            {
                lookup.UnpatchSelf();
                log.LogWarning("Foliage thread manager lookup repair could not be applied. " + error);
            }
        }

        static IEnumerable<CodeInstruction> ReplaceManagerSearch(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var original = typeof(UnityEngine.Object).GetMethods().Single(method =>
                method.Name == "FindObjectOfType" && method.IsGenericMethodDefinition && method.GetParameters().Length == 0)
                .MakeGenericMethod(typeof(UNThreadManager));
            var call = code.Single(instruction => instruction.Calls(original));
            call.operand = AccessTools.DeclaredMethod(typeof(FoliageThreadRegistryRepair), "FindActiveManager");
            return code;
        }

        static UNThreadManager FindActiveManager()
        {
            var managers = FoliagePoolLookupRepair.FindActiveSceneComponents<UNThreadManager>();
            return managers.Count == 0 ? null : managers[0];
        }

        static IEnumerable<CodeInstruction> KeepRegistrations(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var registry = AccessTools.DeclaredField(typeof(ThreadItem), "_threadItems");
            var reset = code.Single(instruction => instruction.opcode == OpCodes.Stsfld && Equals(instruction.operand, registry));
            int index = code.IndexOf(reset);
            if (index == 0 || code[index - 1].opcode != OpCodes.Ldnull || code[index - 1].blocks.Count != 0 || reset.blocks.Count != 0)
                throw new InvalidOperationException("Unexpected foliage registry reset.");

            // Items that enabled before the manager already registered through OnEnable.
            MakeNop(code[index - 1]);
            MakeNop(reset);
            return code;
        }

        static IEnumerable<CodeInstruction> CreateRegistry(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var search = typeof(UnityEngine.Object).GetMethods().Single(method =>
                method.Name == "FindObjectsOfType" && method.IsGenericMethodDefinition && method.GetParameters().Length == 0)
                .MakeGenericMethod(typeof(ThreadItem));
            var toList = typeof(Enumerable).GetMethods().Single(method => method.Name == "ToList" && method.IsGenericMethodDefinition)
                .MakeGenericMethod(typeof(ThreadItem));
            var find = code.Single(instruction => instruction.Calls(search));
            int index = code.IndexOf(find);
            if (index + 1 >= code.Count || !code[index + 1].Calls(toList))
                throw new InvalidOperationException("Unexpected foliage registry initialization.");

            // OnEnable and OnDisable still add and remove each item in the game.
            find.opcode = OpCodes.Newobj;
            find.operand = typeof(List<ThreadItem>).GetConstructor(Type.EmptyTypes);
            MakeNop(code[index + 1]);
            return code;
        }

        static void MakeNop(CodeInstruction instruction)
        {
            instruction.opcode = OpCodes.Nop;
            instruction.operand = null;
        }
    }
}
