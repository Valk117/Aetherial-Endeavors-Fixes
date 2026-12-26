using System;
using BepInEx.Logging;
using HarmonyLib;
using SideLoader;

namespace AetherialEndeavorsFixes
{
    internal static class EnergeticOverloadAnimationFix
    {
        private const string Pack = "johbenji-npcweapons";
        internal static void Install(string managed, ManualLogSource logger)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.EnergeticOverloadAnimation");
            try
            {
                var activate = AccessTools.DeclaredMethod(typeof(AnimationOverrideEffect), "ActivateLocally",
                    new[] { typeof(Character), typeof(object[]) });
                if (activate == null) throw new MissingMethodException("AnimationOverrideEffect.ActivateLocally");
                harmony.Patch(activate, prefix: new HarmonyMethod(typeof(EnergeticOverloadAnimationFix), "AllowOverride"));
                logger.LogInfo("Energetic Overload stock cast animation repair ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Energetic Overload animation repair could not start. " + error);
            }
        }

        private static bool AllowOverride(AnimationOverrideEffect __instance)
        {
            if (__instance.SLPackName != Pack || __instance.AssetBundleName != "animations" ||
                __instance.AnimationClipFileName != "Combination" ||
                __instance.OriginalAnimation != SideLoader.Animation.PlayerAnimationClip.HumanSkillTotemPlacement_a)
                return true;

            var skill = __instance.GetComponentInParent<MeleeSkill>();
            // Keep the effect registered for synchronization. The stock cast still
            // fires the normal animation events and the skill's other effects.
            return !skill || skill.ItemID != -40120;
        }
    }
}
