using System;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class ShopFocusLifetimeFix
    {
        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.ShopFocusLifetime");
            try
            {
                var focus = AccessTools.DeclaredMethod(typeof(ShopMenu), "DelayedFocus", Type.EmptyTypes);
                if (focus == null) throw new MissingMethodException("ShopMenu", "DelayedFocus");
                harmony.Patch(focus, prefix: new HarmonyMethod(typeof(ShopFocusLifetimeFix), "HasOpenMerchant"));
                log.LogInfo("Shop quick-close focus repair ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Shop quick-close focus repair could not start. " + error);
            }
        }

        static bool HasOpenMerchant(ShopMenu __instance)
        {
            // Panel.Show queues focus, but ShopMenu.OnHide may clear the merchant first.
            return __instance.OpenMerchant;
        }
    }
}
