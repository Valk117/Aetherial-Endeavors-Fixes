using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class BladefallBoonFix
    {
        const string DefinitionHash = "dca07df90bef5f618b452cd960716628d494044b58014994d9dde70363dc8e54";
        const string ClassfixesRageHash = "b9bb44d3a5b860bfea75b419c6d4788379ff245efd93be831a567c613adb3e54";
        static bool classfixesRage;
        static string Hash(string path)
        {
            using (var input = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }
        static IEnumerable<string> Definitions(string directory)
        {
            return Candidates(directory, "-1008_Bladefall.xml");
        }
        static IEnumerable<string> Candidates(string directory, string fileName)
        {
            string[] files, children;
            // Other mods can remove temporary texture/backup folders during
            // their Awake. A disappearing unrelated branch must not disable
            // the recognized Bladefall repair for this entire launch.
            try
            {
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) yield break;
                files = Directory.GetFiles(directory, fileName);
                children = Directory.GetDirectories(directory);
            }
            catch (DirectoryNotFoundException) { yield break; }
            catch (FileNotFoundException) { yield break; }
            foreach (var file in files)
            {
                FileAttributes attributes;
                try { attributes = File.GetAttributes(file); }
                catch (FileNotFoundException) { continue; }
                catch (DirectoryNotFoundException) { continue; }
                if ((attributes & FileAttributes.ReparsePoint) == 0) yield return file;
            }
            foreach (var child in children)
            {
                if (child.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) || child.EndsWith(".old", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var file in Candidates(child, fileName)) yield return file;
            }
        }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            Harmony harmony = null;
            try
            {
                var files = Definitions(plugins).ToArray();
                if (files.Length == 0) return;
                if (files.Length != 1 || Hash(files[0]) != DefinitionHash || !DonorSceneFixes.SupportedGame(managed))
                    throw new InvalidOperationException("Bladefall definition or game build differs from the verified build.");
                var customRage = Candidates(plugins, "Rage Amp.xml").ToArray();
                classfixesRage = customRage.Length == 1 && Hash(customRage[0]) == ClassfixesRageHash;
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                var hash = side == null ? "" : Hash(side.Location);
                if (hash != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052" &&
                    hash != "d56a937169c353096818b9a73c8c2aecce65eb2c4eb291dd79d4b717494c14ec")
                    throw new InvalidOperationException("Unsupported SideLoader build.");
                harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.BladefallBoon");
                harmony.Patch(AccessTools.Method(typeof(HasStatusEffectEffectCondition), "CheckIsValid", new[] { typeof(Character) }),
                    postfix: new HarmonyMethod(typeof(BladefallBoonFix), "AfterStatusCheck"));
                logger.LogInfo("Bladefall boon compatibility ready: native amplified Rage supported; verified Classfixes Rage Amp=" + classfixesRage + ".");
            }
            catch (Exception ex)
            {
                if (harmony != null) harmony.UnpatchSelf();
                logger.LogWarning("Bladefall boon compatibility inactive; original requirements retained. " + ex);
            }
        }
        static void AfterStatusCheck(HasStatusEffectEffectCondition __instance, Character __0, ref bool __result)
        {
            // Only extend the one positive activation check in the fingerprinted
            // Dragon Knight skill. Never broaden global boon queries, inverted
            // requirements, owner checks, other skills or altered conditions.
            if (__result || !__instance || !__0 || __instance.Inverse || __instance.Invert || __instance.CheckOwner ||
                __instance.name != "AdditionalActivationConditions" || __instance.DiseaseAge != 0f) return;
            var selector = __instance.StatusEffect;
            if (selector == null || selector.Type != StatusEffectSelector.Types.StatusSpecific ||
                !selector.StatusEffect || selector.StatusEffect.IdentifierName != "Rage") return;
            var skill = __instance.GetComponentsInParent<Skill>(true).FirstOrDefault();
            if (!skill || skill.ItemID != -1008) return;
            // Follow the game's actual base -> amplified prefab reference. This
            // avoids hardcoded translated names and retains native age checking.
            var amplified = selector.StatusEffect.AmplifiedStatus;
            if (amplified && __0.StatusEffectMngr)
                __result = __0.StatusEffectMngr.HasStatusOfAge(amplified, __instance.DiseaseAge);
            // Classfixes converts native amplified Rage into its separately
            // identified stacking Rage Amp boon. Accept only that fingerprinted
            // definition, at any of its existing levels, without altering stacks.
            if (!__result && classfixesRage && __0.StatusEffectMngr)
                __result = __0.StatusEffectMngr.HasStatusOfAge("Rage Amp", __instance.DiseaseAge);
        }
    }
}


