using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class ReportedGameplayFixes
    {
        static readonly Guid GameBuild = new Guid("b490486e-4e30-4f09-a4d3-4194c17394ea");

        internal static void Install(ManualLogSource log)
        {
            if (typeof(Character).Module.ModuleVersionId != GameBuild) return;

            Install(log, "TrainersOfAurai", "c29c6711-6770-4e27-9d1d-368d65934bc2", "Flow",
                assembly => AccessTools.DeclaredMethod(assembly.GetType("AuraiTrainers.FlowManager+<checkFlow>d__6", true), "MoveNext"),
                transpiler: "GuardFlow");
            Install(log, "BackpackExpansion", "d7da411f-e7e1-46f2-80e6-989d776e9c32", "Backpack",
                assembly => AccessTools.DeclaredMethod(assembly.GetType("BackpackExpansion.BagEnchantPatches+Bag_Update", true), "Postfix"),
                transpiler: "GuardBackpackOwner");
            Install(log, "ModifAmorphic.Outward.Transmorphic", "6fc8d7d1-2c8b-43ba-a572-8e43c751e762", "TransmorphicSelection",
                assembly => AccessTools.DeclaredMethod(assembly.GetType("ModifAmorphic.Outward.Modules.Crafting.Services.RecipeDisplayService", true),
                    "ResetRecipeDisplaySelection", new[] { assembly.GetType("ModifAmorphic.Outward.Modules.Crafting.CustomCraftingMenu", true), typeof(bool) }),
                transpiler: "GuardRecipeSelection");
        }

        static void Install(ManualLogSource log, string assemblyName, string build, string name,
            Func<Assembly, MethodInfo> target, string transpiler)
        {
            var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(candidate =>
                candidate.GetName().Name == assemblyName && candidate.ManifestModule.ModuleVersionId == new Guid(build));
            if (assembly == null) return;

            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes." + name);
            try
            {
                var method = target(assembly);
                if (method == null) throw new MissingMethodException(assemblyName, name);
                harmony.Patch(method, transpiler: new HarmonyMethod(typeof(ReportedGameplayFixes), transpiler));
                log.LogInfo("Gameplay repair ready: " + name + ".");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Gameplay repair could not be applied (" + name + "). " + error);
            }
        }

        static IEnumerable<CodeInstruction> GuardFlow(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = instructions.ToList();
            var getInventory = AccessTools.PropertyGetter(typeof(Character), "Inventory");
            int firstCheck = code.FindIndex(instruction => instruction.Calls(getInventory));
            if (firstCheck < 2 || code[firstCheck - 1].opcode != OpCodes.Ldfld ||
                code[firstCheck - 2].opcode != OpCodes.Ldarg_0 || code[code.Count - 2].opcode != OpCodes.Ldc_I4_0 ||
                code[code.Count - 1].opcode != OpCodes.Ret)
                throw new InvalidOperationException("Unexpected Fluid Movements coroutine.");

            var player = (FieldInfo)code[firstCheck - 1].operand;
            if (player.FieldType != typeof(Character))
                throw new InvalidOperationException("Unexpected Fluid Movements player field.");

            var weaponType = AccessTools.Field(typeof(Weapon), "Type");
            var reads = code.Where(instruction => instruction.opcode == OpCodes.Ldfld && Equals(instruction.operand, weaponType)).ToArray();
            if (reads.Length != 6) throw new InvalidOperationException("Unexpected Fluid Movements weapon checks.");
            foreach (var read in reads)
                ReplaceCall(read, "GetFlowWeaponType");

            var done = generator.DefineLabel();
            code[code.Count - 2].labels.Add(done);
            var load = new CodeInstruction(OpCodes.Ldarg_0);
            load.labels.AddRange(code[firstCheck - 2].labels);
            code[firstCheck - 2].labels.Clear();
            code.InsertRange(firstCheck - 2, new[]
            {
                load,
                new CodeInstruction(OpCodes.Ldfld, player),
                new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(ReportedGameplayFixes), "CanCheckFlow")),
                new CodeInstruction(OpCodes.Brfalse, done)
            });
            return code;
        }

        static bool CanCheckFlow(Character player)
        {
            return player && player.Inventory && player.Inventory.SkillKnowledge && player.StatusEffectMngr;
        }

        static Weapon.WeaponType GetFlowWeaponType(Weapon weapon)
        {
            // With no main-hand weapon, use an already excluded value so the mod clears Flow normally.
            return weapon ? weapon.Type : Weapon.WeaponType.Axe_2H;
        }

        static IEnumerable<CodeInstruction> GuardBackpackOwner(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var localPlayer = AccessTools.PropertyGetter(typeof(Character), "IsLocalPlayer");
            ReplaceCall(code.Single(instruction => instruction.Calls(localPlayer)), "HasLocalOwner");
            return code;
        }

        static bool HasLocalOwner(Character owner)
        {
            return owner && owner.IsLocalPlayer;
        }

        static void ReplaceCall(CodeInstruction instruction, string method)
        {
            instruction.opcode = OpCodes.Call;
            instruction.operand = AccessTools.DeclaredMethod(typeof(ReportedGameplayFixes), method);
        }

        static IEnumerable<CodeInstruction> GuardRecipeSelection(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var select = AccessTools.DeclaredMethod(typeof(CraftingMenu), "OnRecipeSelected", new[] { typeof(int), typeof(bool) });
            var state = typeof(RecipeSelectionState);
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(state.TypeHandle);
            ReplaceCall(code.Single(instruction => instruction.Calls(select)), "SelectAvailableRecipe");
            return code;
        }

        static class RecipeSelectionState
        {
            internal static readonly FieldInfo Last = RequiredField("m_lastRecipeIndex");
            internal static readonly FieldInfo LastCrafted = RequiredField("m_lastCraftedRecipeIndex");
            internal static readonly FieldInfo Displays = RequiredField("m_recipeDisplays");
            internal static readonly FieldInfo Recipes = RequiredField("m_complexeRecipes");

            static RecipeSelectionState() { }

            static FieldInfo RequiredField(string name)
            {
                var field = AccessTools.DeclaredField(typeof(CraftingMenu), name);
                if (field == null) throw new MissingFieldException(typeof(CraftingMenu).FullName, name);
                return field;
            }
        }

        static void SelectAvailableRecipe(CraftingMenu menu, int index, bool forceRefresh)
        {
            var displays = (List<RecipeDisplay>)RecipeSelectionState.Displays.GetValue(menu);
            var recipes = (List<KeyValuePair<int, Recipe>>)RecipeSelectionState.Recipes.GetValue(menu);
            int count = Math.Min(displays.Count, recipes.Count);
            int last = (int)RecipeSelectionState.Last.GetValue(menu);
            int lastCrafted = (int)RecipeSelectionState.LastCrafted.GetValue(menu);
            // The mod rebuilds the list before this call. A former row may now be gone.
            if (last < -1 || last >= count) RecipeSelectionState.Last.SetValue(menu, -1);
            if (lastCrafted < -1 || lastCrafted >= count) RecipeSelectionState.LastCrafted.SetValue(menu, -1);
            menu.OnRecipeSelected(index >= 0 && index < count ? index : -1, forceRefresh);
        }
    }
}
