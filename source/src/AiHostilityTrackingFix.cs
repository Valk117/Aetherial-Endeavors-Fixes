using System;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class AiHostilityTrackingFix
    {
        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.AiHostility");
            try
            {
                var engage = AccessTools.DeclaredMethod(typeof(Character), "AddCombatEngagement", new[] { typeof(Character) });
                if (engage == null) throw new MissingMethodException("Character", "AddCombatEngagement");
                harmony.Patch(engage, prefix: new HarmonyMethod(typeof(AiHostilityTrackingFix), "HasCombatController"));
                log.LogInfo("Enemy AI hostility initialization repair ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Enemy AI hostility initialization repair could not start. " + error);
            }
        }

        static bool HasCombatController(Character __0)
        {
            if (!__0) return false;
            if (!PhotonNetwork.isMasterClient || !__0.IsAI) return true;

            // Native engagement adds the enemy before starting AI hostility tracking.
            // Defer that entire registration until it can finish with a live controller.
            var ai = __0.CharacterControl as CharacterAI;
            return ai && ai.isActiveAndEnabled;
        }
    }
}
