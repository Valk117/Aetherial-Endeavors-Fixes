using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class GoldenVowBoonFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.GoldenVowBoon";
        const string DefinitionHash = "6cd44d4b494d115ad8ef8d5c047bcaa8e656187ea359983195a4d01c5c8e8f7f";
        const string ClassfixesDisciplineHash = "bea2140a9a34152d896d3f53a2e78768065ffd8295b161b5baacc3e324cb0da1";
        static bool classfixesDiscipline;
        static string Hash(string path)
        {
            using (var input = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }
        static IEnumerable<string> Candidates(string directory, string fileName)
        {
            string[] files, children;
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
            var harmony = new Harmony(Owner);
            harmony.UnpatchSelf();
            classfixesDiscipline = false;
            try
            {
                var files = Candidates(plugins, "-30206_ Golden Vow.xml").ToArray();
                if (files.Length == 0) return;
                if (files.Length != 1 || Hash(files[0]) != DefinitionHash || !DonorSceneFixes.SupportedGame(managed))
                    throw new InvalidOperationException("Golden Vow definition or game build differs from the verified build.");
                var custom = Candidates(plugins, "Discipline Amp.xml").ToArray();
                classfixesDiscipline = custom.Length == 1 && Hash(custom[0]) == ClassfixesDisciplineHash;
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                var hash = side == null ? "" : Hash(side.Location);
                if (hash != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052" &&
                    hash != "d56a937169c353096818b9a73c8c2aecce65eb2c4eb291dd79d4b717494c14ec")
                    throw new InvalidOperationException("Unsupported SideLoader build.");
                harmony.Patch(AccessTools.Method(typeof(HasStatusEffectEffectCondition), "CheckIsValid", new[] { typeof(Character) }),
                    postfix: new HarmonyMethod(typeof(GoldenVowBoonFix), "AfterStatusCheck"));
                logger.LogInfo("Golden Vow boon compatibility ready: native amplified Discipline supported; verified Classfixes Discipline Amp=" + classfixesDiscipline + ".");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                classfixesDiscipline = false;
                logger.LogWarning("Golden Vow boon compatibility inactive; original requirements retained. " + ex);
            }
        }
        static void AfterStatusCheck(HasStatusEffectEffectCondition __instance, Character __0, ref bool __result)
        {
            if (__result || !__instance || !__0 || __instance.Inverse || __instance.Invert || __instance.CheckOwner ||
                __instance.name != "Discipline" || __instance.DiseaseAge != 0f) return;
            var parent = __instance.transform.parent;
            if (!parent || parent.name != "AdditionalActivationConditions") return;
            var skill = __instance.GetComponentsInParent<Skill>(true).FirstOrDefault();
            if (!skill || skill.ItemID != -30206 || parent.parent != skill.transform) return;
            var selector = __instance.StatusEffect;
            if (selector == null || selector.Type != StatusEffectSelector.Types.StatusSpecific ||
                !selector.StatusEffect || selector.StatusEffect.IdentifierName != "Discipline") return;
            if (!__0.StatusEffectMngr) return;
            // Extend only this skill's positive Discipline activation condition.
            // Keep native age checks and the actual base -> amplified link.
            var amplified = selector.StatusEffect.AmplifiedStatus;
            if (amplified) __result = __0.StatusEffectMngr.HasStatusOfAge(amplified, __instance.DiseaseAge);
            if (!__result && classfixesDiscipline)
                __result = __0.StatusEffectMngr.HasStatusOfAge("Discipline Amp", __instance.DiseaseAge);
        }
    }
}
