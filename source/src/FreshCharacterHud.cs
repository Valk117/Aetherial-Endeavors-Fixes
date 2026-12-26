using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class FreshCharacterHud
    {
        static ManualLogSource log;
        static FieldInfo visibility;

        internal static void Install(string managed, ManualLogSource logger)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            log = logger;
            var h = new Harmony("Outwardz.AetherialEndeavorsFixes.FreshHUD");
            try
            {
                visibility = Field(typeof(OptionManager), "m_playerShowHUD");
                h.Patch(AccessTools.Method(typeof(SplitPlayer), "ConfirmSaveSelection"),
                    postfix: new HarmonyMethod(typeof(FreshCharacterHud), "Selected"));
            }
            catch (Exception ex) { log.LogWarning("New character HUD unavailable: " + ex.Message); }
        }

        static FieldInfo Field(Type type, string name)
        {
            var field = AccessTools.Field(type, name);
            if (field == null) throw new MissingFieldException(type.Name, name);
            return field;
        }

        static void Selected(SplitPlayer __instance)
        {
            try
            {
                var save = __instance.ChosenSave;
                if (save == null || save.PSave == null || !save.PSave.NewSave) return;
                var options = OptionManager.Instance;
                var flags = visibility.GetValue(null) as bool[];
                int index = __instance.RewiredID;
                if (!options || !options.OptionsLoaded || flags == null || index < 0 || index >= flags.Length) return;
                // Set only this local slot. Applying all options here would also reset graphics.
                bool changed = !flags[index];
                flags[index] = true;
                if (__instance.CharUI) __instance.CharUI.RefreshHUDVisibility();
                if (changed && !options.PendingChanges) options.Save();
                log.LogInfo("Fresh character HUD enabled for local slot " + index + ", changed=" + changed);
            }
            catch (Exception ex) { log.LogWarning("Fresh character HUD: " + ex.Message); }
        }
    }
}
