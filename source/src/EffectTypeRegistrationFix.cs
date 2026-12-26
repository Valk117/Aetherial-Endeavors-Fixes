using System;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class EffectTypeRegistrationFix
    {
        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.EffectTypeRegistration");
            try
            {
                var selector = AccessTools.DeclaredField(typeof(Effect), "m_effectType");
                var getter = AccessTools.PropertyGetter(typeof(Effect), "EffectType");
                if (selector == null || selector.FieldType != typeof(EffectTypeSelector) || getter == null)
                    throw new InvalidOperationException("Effect type selector layout changed.");
                harmony.Patch(getter, prefix: new HarmonyMethod(typeof(EffectTypeRegistrationFix), "RestoreSelector"));
                log.LogInfo("Effect type registration repair ready for effects without a serialized selector.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Effect type registration repair could not start. " + error);
            }
        }

        static void RestoreSelector(ref EffectTypeSelector ___m_effectType)
        {
            // An empty native selector resolves to the untyped effect family.
            if (___m_effectType == null) ___m_effectType = new EffectTypeSelector();
        }
    }
}
