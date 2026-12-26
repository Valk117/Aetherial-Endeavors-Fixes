using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using SideLoader;
using SideLoader.Model;

namespace AetherialEndeavorsFixes
{
    internal static class BlackroseCookingMasterFix
    {
        private const string BasePack = "cooking_master";
        private const string BlackrosePack = "blackrose_cooking_master";
        private const string FermentationStatus = "fermentationtools";
        private const string Poutine = "PoutineRecipe-custom";
        private const string Withdrawal = "Ambraine Withdrawal";
        private const string WithdrawalPreEffects = "AmbraineWithdrawalPreEffects";
        private const int FermentationTools = -36004;
        private const int GourmetMastery = -36037;
        private const int CrabCakes = -58004;
        private const int GiantsCooking = -58006;

        private static Func<ContentTemplate, string> packName;
        private static FieldInfo recipes;
        private static bool hasGourmetMastery;
        private static bool hasGiantsCooking;

        internal static void Install(ManualLogSource log)
        {
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.BlackroseCookingMaster");
            try
            {
                packName = (Func<ContentTemplate, string>)Delegate.CreateDelegate(typeof(Func<ContentTemplate, string>),
                    AccessTools.PropertyGetter(typeof(ContentTemplate), "SerializedSLPackName"));
                recipes = AccessTools.DeclaredField(typeof(RecipeManager), "m_recipes");
                if (recipes == null) throw new MissingFieldException("RecipeManager", "m_recipes");
                harmony.Patch(AccessTools.DeclaredMethod(typeof(TemplateDependancySolver), "SolveDependencies"),
                    postfix: Patch("MergeCookingTemplates"));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(CharacterRecipeKnowledge), "LoadRecipe"),
                    postfix: Patch("RestoreCookingSkills"));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(CharacterSkillKnowledge), "AddItem"),
                    postfix: Patch("OnCookingSkillLearned"));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(StatusEffectManager), "AddStatusEffect",
                    new[] { typeof(StatusEffect), typeof(Character), typeof(string[]) }), prefix: Patch("AllowStatus"));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(StatusEffectManager), "AddStatusEffectBuildUp",
                    new[] { typeof(StatusEffect), typeof(float), typeof(Character) }), prefix: Patch("AllowStatus"));
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Blackrose Cooking Master compatibility could not start. " + error);
            }
        }

        private static HarmonyMethod Patch(string method)
        {
            return new HarmonyMethod(typeof(BlackroseCookingMasterFix), method);
        }

        private static void MergeCookingTemplates(List<ContentTemplate> __result)
        {
            if (__result == null) return;
            if (__result.Count != 0 && __result[0] is SL_Item)
            {
                var crabCakes = __result.OfType<SL_Item>().FirstOrDefault(item =>
                    item.New_ItemID == CrabCakes && packName(item) == BlackrosePack);
                FixCrabCakesMana(crabCakes);
                var addonSkills = __result.OfType<SL_Skill>().Where(skill => packName(skill) == BlackrosePack).ToArray();
                var gourmet = addonSkills.FirstOrDefault(skill => skill.New_ItemID == GourmetMastery);
                var tools = addonSkills.FirstOrDefault(skill => skill.New_ItemID == FermentationTools);
                hasGourmetMastery = gourmet != null;
                hasGiantsCooking = addonSkills.Any(skill => skill.New_ItemID == GiantsCooking);
                foreach (var skill in __result.OfType<SL_Skill>())
                {
                    if (packName(skill) != BasePack) continue;
                    if (tools != null && skill.New_ItemID == FermentationTools && skill.Target_ItemID == tools.Target_ItemID &&
                        !string.IsNullOrEmpty(tools.Description))
                        skill.Description = tools.Description;
                    if (gourmet != null && skill.New_ItemID == GourmetMastery && skill.Target_ItemID == gourmet.Target_ItemID)
                        MergePoutine(skill, gourmet);
                }
            }
            else
            {
                var stealth = __result.OfType<SL_StatusEffect>().FirstOrDefault(status =>
                    status.NewStatusID == -36015 && status.StatusIdentifier == "Stealth Up 2" && packName(status) == BasePack);
                if (stealth != null && stealth.Description == "Stealth increased by 50%")
                    stealth.Description = "Detectability and visual detectability reduced by 30.";
                var fermentation = __result.OfType<SL_StatusEffect>().Where(status =>
                    status.StatusIdentifier == FermentationStatus && status.NewStatusID == FermentationTools).ToArray();
                var addon = fermentation.FirstOrDefault(status => packName(status) == BlackrosePack);
                var milk = addon == null || addon.Effects == null ? null :
                    addon.Effects.FirstOrDefault(branch => branch.TransformName == "ActivationMilk");
                if (milk == null) return;
                foreach (var status in fermentation)
                {
                    if (packName(status) != BasePack || status.TargetStatusIdentifier != addon.TargetStatusIdentifier ||
                        status.Effects == null || status.Effects.Any(branch => branch.TransformName == "ActivationMilk"))
                        continue;
                    // Preserve the base jam recipes and use the add-on's milk requirements, timing and yield.
                    status.Effects = status.Effects.Concat(new[] { milk }).ToArray();
                }
            }
        }

        private static void FixCrabCakesMana(SL_Item item)
        {
            if (item == null || item.EffectTransforms == null) return;
            var chefBonus = item.EffectTransforms.FirstOrDefault(effect => effect.TransformName == "NormalEffectsChef");
            if (chefBonus == null || chefBonus.Effects == null) return;
            foreach (var mana in chefBonus.Effects.OfType<SL_AffectMana>())
            {
                // The omitted type in Blackrose 1.1.1 defaults to spending mana.
                if (mana.AffectType == AffectMana.AffectTypes.Use && mana.AffectQuantity == 30f && !mana.IsModifier)
                    mana.AffectType = AffectMana.AffectTypes.Restaure;
            }
        }

        private static void MergePoutine(SL_Skill skill, SL_Skill addon)
        {
            var target = PassiveEffects(skill);
            var source = PassiveEffects(addon);
            if (target == null || source == null || target.Effects == null || source.Effects == null ||
                target.Effects.Any(IsPoutineEffect)) return;
            var learn = source.Effects.FirstOrDefault(IsPoutineEffect);
            if (learn != null) target.Effects = target.Effects.Concat(new[] { learn }).ToArray();
        }

        private static SL_EffectTransform PassiveEffects(SL_Skill skill)
        {
            return skill.EffectTransforms == null ? null :
                skill.EffectTransforms.FirstOrDefault(transform => transform.TransformName == "PassiveEffects");
        }

        private static bool IsPoutineEffect(SL_Effect effect)
        {
            var type = effect.GetType();
            if (type.Name != "SL_LearnRecipeEffect") return false;
            var uid = AccessTools.Field(type, "RecipeUID");
            return uid != null && (string)uid.GetValue(effect) == Poutine;
        }

        private static void RestoreCookingSkills(CharacterRecipeKnowledge __instance, Character ___m_character)
        {
            var owner = ___m_character;
            var skills = LocalSkills(owner);
            if (!skills) return;
            if (hasGiantsCooking && skills.IsItemLearned(GiantsCooking))
                ClearWithdrawal(owner);
            if (!hasGourmetMastery || !skills.IsItemLearned(GourmetMastery) || __instance.IsRecipeLearned(Poutine))
                return;
            Recipe recipe;
            var definitions = (Dictionary<string, Recipe>)recipes.GetValue(RecipeManager.Instance);
            if (definitions.TryGetValue(Poutine, out recipe) && recipe)
                __instance.LearnRecipe(recipe);
        }

        private static void OnCookingSkillLearned(Item __0, Character ___m_character)
        {
            if (hasGiantsCooking && __0 && __0.ItemID == GiantsCooking && ___m_character && ___m_character.IsLocalPlayer)
                ClearWithdrawal(___m_character);
        }

        private static void ClearWithdrawal(Character owner)
        {
            var statuses = owner.StatusEffectMngr;
            if (!statuses) return;
            statuses.RemoveStatusWithIdentifierName(WithdrawalPreEffects);
            statuses.RemoveStatusWithIdentifierName(Withdrawal);
        }

        private static CharacterSkillKnowledge LocalSkills(Character owner)
        {
            // Saved statuses can be loaded before the inventory's skill knowledge exists.
            return owner && owner.IsLocalPlayer && owner.Inventory ? owner.Inventory.SkillKnowledge : null;
        }

        private static bool AllowStatus(StatusEffect __0, Character ___m_character)
        {
            if (!hasGiantsCooking || !__0 ||
                (__0.IdentifierName != Withdrawal && __0.IdentifierName != WithdrawalPreEffects))
                return true;
            var skills = LocalSkills(___m_character);
            return !skills || !skills.IsItemLearned(GiantsCooking);
        }
    }
}
