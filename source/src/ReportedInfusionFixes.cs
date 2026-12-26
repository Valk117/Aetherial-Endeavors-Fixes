using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class ReportedInfusionFixes
    {
        static bool shield, divine, crusader;
        static string Hash(string path)
        {
            using (var input = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }
        static IEnumerable<string> Find(string directory, string name)
        {
            string[] files, children;
            try {
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) yield break;
                files = Directory.GetFiles(directory, name); children = Directory.GetDirectories(directory);
            } catch (DirectoryNotFoundException) { yield break; } catch (FileNotFoundException) { yield break; }
            foreach (var file in files) {
                FileAttributes attributes;
                try { attributes = File.GetAttributes(file); }
                catch (FileNotFoundException) { continue; } catch (DirectoryNotFoundException) { continue; }
                if ((attributes & FileAttributes.ReparsePoint) == 0) yield return file;
            }
            foreach (var child in children) {
                if (child.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) || child.EndsWith(".old", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var file in Find(child, name)) yield return file;
            }
        }
        static bool Verified(string plugins, string name, string hash, ManualLogSource log)
        {
            var files = Find(plugins, name).ToArray();
            if (files.Length == 0) return false;
            if (files.Length == 1 && Hash(files[0]) == hash) return true;
            log.LogWarning("Infusion compatibility skipped for unrecognized or duplicate " + name + ".");
            return false;
        }
        internal static void Install(string plugins, string managed, ManualLogSource log)
        {
            Harmony harmony = null;
            try {
                if (!DonorSceneFixes.SupportedGame(managed)) throw new InvalidOperationException("Unsupported game build.");
                shield = Verified(plugins, "-1004_Roaring Flames.xml", "eac13b7f06d21cbcfc51c12b15a9d88731cbe4352e6e8db4f5663f2a43214a8d", log)
                    && Verified(plugins, "214_ShieldAbsorbFire.xml", "c545bacfe66a760e71c8cfcb882bee8f908515aaeebd557ca04045c8c17af702", log);
                divine = Verified(plugins, "CrusadersEquipment.dll", "c258f802703c130640bd2af59736d2f704f41fc287af66295f0e8f82436f961f", log);
                crusader = Verified(plugins, "Crusader.dll", "dc4f1dedbc77f5dbb6a72c855e5af5510e2c68516d2d58c1cebaece9c20243cb", log);
                if (!shield && !divine && !crusader) return;
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                var hash = side == null ? "" : Hash(side.Location);
                if (hash != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052" && hash != "d56a937169c353096818b9a73c8c2aecce65eb2c4eb291dd79d4b717494c14ec")
                    throw new InvalidOperationException("Unsupported SideLoader build.");
                harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.ReportedInfusions");
                if (shield) harmony.Patch(AccessTools.Method(typeof(ImbueWeapon), "TryTriggerConditions"), prefix: new HarmonyMethod(typeof(ReportedInfusionFixes), "BeforeShieldInfusion"));
                if (divine || crusader) harmony.Patch(AccessTools.Method(typeof(ImbueEffectORCondition), "CheckIsValid", new[] { typeof(Character) }), postfix: new HarmonyMethod(typeof(ReportedInfusionFixes), "AfterImbueCheck"));
                log.LogInfo("Infusion compatibility ready: Roaring Flames shield restriction=" + shield + ", Divine Flame dispatch=" + divine + ", Crusader Dispersion=" + crusader + ".");
            } catch (Exception ex) {
                if (harmony != null) harmony.UnpatchSelf();
                shield = divine = crusader = false;
                log.LogWarning("Reported infusion compatibility inactive; original behavior retained. " + ex);
            }
        }
        static bool BeforeShieldInfusion(ImbueWeapon __instance, ref bool __result)
        {
            if (!shield || !__instance || !__instance.ImbuedEffect || __instance.ImbuedEffect.PresetID != 696 || __instance.AffectSlot != Weapon.WeaponSlot.OffHand) return true;
            var skill = __instance.ParentItem;
            if (!skill || skill.ItemID != -1004) return true;
            var owner = __instance.OwnerCharacter;
            if (owner && owner.LeftHandWeapon && owner.LeftHandWeapon.Type == Weapon.WeaponType.Shield) return true;
            // Gate only the shield-specific effect. FireWard and the main-hand
            // infusion are separate effects and retain their native execution.
            __result = false;
            return false;
        }
        static bool Matches(ImbueEffectORCondition condition, string name, params int[] expected)
        {
            return condition.name == name && condition.ImbueEffectPresets != null &&
                condition.ImbueEffectPresets.Length == expected.Length &&
                condition.ImbueEffectPresets.All(p => p && expected.Contains(p.PresetID)) &&
                expected.All(id => condition.ImbueEffectPresets.Any(p => p && p.PresetID == id));
        }
        static void AfterImbueCheck(ImbueEffectORCondition __instance, Character __0, ref bool __result)
        {
            if (__result || !__instance || !__0 || __instance.Invert || __instance.AnyImbue || __instance.WeaponToCheck != Weapon.WeaponSlot.MainHand) return;
            var skill = __instance.GetComponentsInParent<Skill>(true).FirstOrDefault();
            if (!skill || (skill.ItemID != 8200310 && skill.ItemID != 8100510)) return;
            int presetID;
            if (divine && Matches(__instance, "NormalFire", 217, 203, 202)) presetID = 273;
            else if (crusader && skill.ItemID == 8100510 && Matches(__instance, "NormalBolt", 219, 207, 206)) presetID = 270;
            // Crusader routes Bone Shivering Weapon through the ethereal branch of its other discharge skills.
            else if (crusader && skill.ItemID == 8100510 && Matches(__instance, "NormalEthereal", 220, 208, 223)) presetID = 271;
            else return;
            var weapon = __0.CurrentWeapon;
            if (!weapon || !weapon.Imbued || ResourcesPrefabManager.Instance == null) return;
            var preset = ResourcesPrefabManager.Instance.GetEffectPreset(presetID) as ImbueEffectPreset;
            if (preset) __result = weapon.HasImbuePreset(preset);
        }
    }
}
