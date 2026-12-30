using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using SideLoader;

namespace AetherialEndeavorsFixes
{
    internal static class OrnatePistolForgeFireFix
    {
        private const int PistolForgeFire = 110;
        private const int FlashMoss = 6000390;
        private const int ApolloIncense = 6000180;
        private const int OrnatePistol = 5110120;
        private static readonly object PreviewMarker = new object();
        private static readonly ConditionalWeakTable<ProjectileWeapon, object> Previews =
            new ConditionalWeakTable<ProjectileWeapon, object>();
        private static ManualLogSource log;

        internal static void Install(ManualLogSource logger)
        {
            if (AccessTools.TypeByName("SideLoader.SL_EnchantmentRecipe") == null) return;
            try
            {
                log = logger;
                var apply = AccessTools.DeclaredMethod(typeof(SL_EnchantmentRecipe), "Internal_ApplyTemplate", Type.EmptyTypes);
                if (apply == null) throw new MissingMethodException("SL_EnchantmentRecipe.Internal_ApplyTemplate");
                new Harmony("Outwardz.AetherialEndeavorsFixes.OrnatePistolForgeFire").Patch(apply,
                    prefix: new HarmonyMethod(typeof(OrnatePistolForgeFireFix), "CorrectIncense"));
            }
            catch (Exception error)
            {
                logger.LogWarning("Ornate Pistol Forge Fire recipe fix could not start. " + error);
            }
            InstallPreviewFix(logger);
        }

        private static void CorrectIncense(SL_EnchantmentRecipe __instance)
        {
            if (__instance.EnchantmentID != PistolForgeFire || __instance.IncenseItemID != FlashMoss ||
                __instance.Name != "Forge Fire" || __instance.CompatibleEquipment.RequiredTag != "Trinket")
                return;

            var equipment = __instance.CompatibleEquipment.Equipments;
            if (equipment == null || equipment.Length != 1 ||
                equipment[0].SelectorType != SL_EnchantmentRecipe.IngredientTypes.SpecificItem ||
                equipment[0].SelectorValue != "5110120")
                return;

            // The Forge Fire scroll displays the incense of its first recipe.
            // Match that Apollo Incense requirement while retaining the pistol's own effect and layout.
            __instance.IncenseItemID = ApolloIncense;
            log.LogInfo("Corrected the Ornate Pistol Forge Fire recipe to use Apollo Incense.");
        }

        private static void InstallPreviewFix(ManualLogSource logger)
        {
            var prefabType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("ModifAmorphic.Outward.Transmorphic.Enchanting.Results.EnchantPrefabs", false)).FirstOrDefault(t => t != null);
            if (prefabType == null) return;

            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.OrnatePistolForgeFirePreview");
            try
            {
                var create = AccessTools.DeclaredMethod(prefabType, "CreateRecipeResultPrefab",
                    new[] { typeof(EnchantmentRecipe), typeof(int), typeof(bool) });
                if (create == null || create.ReturnType != typeof(Equipment))
                    throw new MissingMethodException("EnchantPrefabs.CreateRecipeResultPrefab");
                harmony.Patch(create, postfix: new HarmonyMethod(typeof(OrnatePistolForgeFireFix), "MarkPreview"));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(ProjectileWeapon), "GetDamage"),
                    transpiler: new HarmonyMethod(typeof(OrnatePistolForgeFireFix), "PreviewDamage"));
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Transmorphic's Ornate Pistol Forge Fire preview fix could not start. " + error);
            }
        }

        private static void MarkPreview(EnchantmentRecipe __0, int __1, Equipment __result)
        {
            var pistol = __result as ProjectileWeapon;
            if (__0 && __0.ResultID == PistolForgeFire && __1 == OrnatePistol && pistol)
                Previews.GetValue(pistol, _ => PreviewMarker);
        }

        private static IEnumerable<CodeInstruction> PreviewDamage(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var ammunition = AccessTools.Method(typeof(WeaponLoadout), "GetAmmunitionDamage");
            var index = code.FindIndex(instruction => instruction.Calls(ammunition));
            if (index < 0 || code.Count(instruction => instruction.Calls(ammunition)) != 1)
                throw new InvalidOperationException("Unexpected ProjectileWeapon.GetDamage ammunition call.");

            // The preview has the pistol's base stats but no ammunition loadout.
            // Leave the game's base damage calculation intact.
            var call = code[index];
            var loadWeapon = new CodeInstruction(OpCodes.Ldarg_0);
            loadWeapon.labels.AddRange(call.labels);
            loadWeapon.blocks.AddRange(call.blocks);
            call.labels.Clear();
            call.blocks.Clear();
            code.Insert(index, loadWeapon);
            call.opcode = OpCodes.Call;
            call.operand = AccessTools.DeclaredMethod(typeof(OrnatePistolForgeFireFix), "GetPreviewAmmunitionDamage");
            return code;
        }

        private static DamageList GetPreviewAmmunitionDamage(WeaponLoadout loadout, bool amplify, ProjectileWeapon weapon)
        {
            object marker;
            if (loadout == null && Previews.TryGetValue(weapon, out marker)) return null;
            return loadout.GetAmmunitionDamage(amplify);
        }
    }
}
