using System;
using System.Globalization;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using SideLoader;

namespace AetherialEndeavorsFixes
{
    internal static class ElementalArmoryRecipeCompatibility
    {
        private const string Pack = "feykat-ElementalArmoryStormcancerAddon";
        private const string EmberReverseRecipe = "Ember Handgun TO Pistol Recipe";
        private const string MistReverseRecipe = "Mist Handgun TO Pistol Recipe";
        private static Func<object, string> packName, fileName;
        private static ManualLogSource log;

        internal static void Install(ManualLogSource logger)
        {
            var recipe = AccessTools.TypeByName("SideLoader.SL_Recipe");
            if (recipe == null) return;

            try
            {
                packName = TemplateProperty(recipe, "SerializedSLPackName");
                fileName = TemplateProperty(recipe, "SerializedFilename");
                var apply = AccessTools.DeclaredMethod(recipe, "Internal_ApplyRecipe", Type.EmptyTypes);
                if (apply == null) throw new MissingMethodException(recipe.FullName, "Internal_ApplyRecipe");
                log = logger;
                new Harmony("Outwardz.AetherialEndeavorsFixes.ElementalArmoryRecipes").Patch(apply,
                    prefix: new HarmonyMethod(typeof(ElementalArmoryRecipeCompatibility), "BeforeRecipe"));
            }
            catch (Exception error)
            {
                logger.LogWarning("Elemental Armory recipe compatibility could not start. " + error);
            }
        }

        private static Func<object, string> TemplateProperty(Type recipe, string name)
        {
            var getter = AccessTools.DeclaredPropertyGetter(recipe.BaseType, name);
            if (getter == null || getter.ReturnType != typeof(string))
                throw new MissingMemberException(recipe.BaseType.FullName, name);
            return template => (string)getter.Invoke(template, null);
        }

        private static bool IsClassfixesFirearm(int id)
        {
            return id == -35099 || (id >= -70159 && id <= -70150) || (id >= -70199 && id <= -70190);
        }

        private static int SpecificIngredientId(SL_Recipe.Ingredient ingredient)
        {
            if (ingredient == null || ingredient.Type != RecipeIngredient.ActionTypes.AddSpecificIngredient) return 0;
            if (ingredient.Ingredient_ItemID.HasValue) return ingredient.Ingredient_ItemID.Value;
            int id;
            return int.TryParse(ingredient.SelectorValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out id) ? id : 0;
        }

        private static bool BeforeRecipe(SL_Recipe __instance)
        {
            if (__instance.StationType != Recipe.CraftingType.Survival || packName(__instance) != Pack ||
                __instance.Ingredients == null || __instance.Results == null || __instance.Results.Count != 1 ||
                __instance.Results[0] == null)
                return true;

            var result = __instance.Results[0];
            // The Ember file ships a copy of Mist's recipe. Keep the existing
            // Mist UID for saves that already know it.
            if (__instance.UID == MistReverseRecipe && fileName(__instance) == EmberReverseRecipe &&
                result.ItemID == -70110 && result.Quantity == 1 && __instance.Ingredients.Count == 2 &&
                SpecificIngredientId(__instance.Ingredients[0]) == -70150 &&
                SpecificIngredientId(__instance.Ingredients[1]) == 6500090)
            {
                __instance.UID = EmberReverseRecipe;
                __instance.Ingredients[0].Ingredient_ItemID = -70152;
                __instance.Ingredients[0].SelectorValue = "-70152";
                result.ItemID = -70112;
            }

            var prefabs = ResourcesPrefabManager.Instance;
            if (prefabs == null) return true;
            int missingId = IsClassfixesFirearm(result.ItemID) && !prefabs.GetItemPrefab(result.ItemID)
                ? result.ItemID
                : __instance.Ingredients.Select(SpecificIngredientId)
                    .FirstOrDefault(id => IsClassfixesFirearm(id) && !prefabs.GetItemPrefab(id));
            if (missingId == 0) return true;

            log.LogDebug("Optional Elemental Armory recipe skipped: " + __instance.UID + " requires item " + missingId + ".");
            return false;
        }
    }
}
