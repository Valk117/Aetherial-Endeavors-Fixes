using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class FoodSpeedRestFix
    {
        private const string FoodSpeedStatus = "Food Speed Up";
        private const string RestFamily = "IWML8_Dmp06MjGSh6eF8Lg";
        private const string FoodSpeedFamily = "6VC0-ojsS0Oebt2a1bmbYw";
        private static FieldInfo familyUid;
        private static FieldInfo familyMode;
        private static FieldInfo boundFamily;
        private static ManualLogSource log;

        internal static void Install(ManualLogSource logger)
        {
            try
            {
                log = logger;
                familyUid = AccessTools.DeclaredField(typeof(StatusEffectFamily), "m_uid");
                familyMode = AccessTools.DeclaredField(typeof(StatusEffect), "m_familyMode");
                boundFamily = AccessTools.DeclaredField(typeof(StatusEffect), "m_bindFamily");
                var load = AccessTools.DeclaredMethod(typeof(ResourcesPrefabManager), "LoadStatusEffectPrefabs");
                if (load == null || familyUid == null || familyMode == null || boundFamily == null)
                    throw new MissingMemberException("Could not resolve the status prefab loader or family fields.");
                new Harmony("Outwardz.AetherialEndeavorsFixes.FoodSpeedRest").Patch(load,
                    postfix: new HarmonyMethod(typeof(FoodSpeedRestFix), "SeparateFoodSpeed"));
            }
            catch (Exception error)
            {
                logger.LogWarning("Food speed and sleep compatibility fix could not start. " + error);
            }
        }

        private static void SeparateFoodSpeed(ResourcesPrefabManager __instance)
        {
            var speed = __instance.GetStatusEffectPrefab(FoodSpeedStatus);
            if (!speed || speed.EffectFamily == null || speed.EffectFamily.UID.Value != RestFamily)
                return;

            // Preserve the prefab and its identifier for existing item, save and network references.
            // Bind a copy so Override still refreshes food speed without replacing a sleep status.
            var original = speed.EffectFamily;
            var separate = new StatusEffectFamily
            {
                Name = FoodSpeedStatus,
                StackBehavior = original.StackBehavior,
                MaxStackCount = original.MaxStackCount,
                LengthType = original.LengthType,
                EffectSignature = original.EffectSignature
            };
            familyUid.SetValue(separate, new UID(FoodSpeedFamily));
            boundFamily.SetValue(speed, separate);
            familyMode.SetValue(speed, StatusEffect.FamilyModes.Bind);
            log.LogInfo("Separated Food Speed Up from the sleep buff family.");
        }
    }
}
