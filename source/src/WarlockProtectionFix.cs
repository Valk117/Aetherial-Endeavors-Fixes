using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class WarlockProtectionFix
    {
        static ManualLogSource log;
        static Type skillType;
        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            string xml = Path.Combine(plugins, "Steadfasty-Warlock_Skill_Tree/SideLoader/Items/Unholy Resilience/Unholy Resilience.xml");
            if (!File.Exists(xml)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.WarlockProtection");
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed) || Hash(xml) != "77e4474636f846579ffc25ecd9e6a5e41277fa56b0b29323240c2ddcfc99a1eb")
                    throw new InvalidOperationException("Unsupported Warlock definition or game.");
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null || Hash(side.Location) != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052")
                    throw new InvalidOperationException("Unsupported SideLoader build.");
                skillType = side.GetType("SideLoader.SL_Skill", true);
                log = logger;
                harmony.Patch(AccessTools.DeclaredMethod(side.GetType("SideLoader.SL_Item", true), "OnLateApply"), prefix: new HarmonyMethod(typeof(WarlockProtectionFix), "BeforeApply"));
                log.LogInfo("Warlock Unholy Resilience protection repair ready.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Warlock protection repair inactive; original definition retained. " + ex);
            }
        }
        static object Get(object instance, string name) { return instance.GetType().GetField(name).GetValue(instance); }
        static object[] Values(object instance, string name) { return ((Array)Get(instance, name)).Cast<object>().ToArray(); }
        internal static bool TryRepair(object template)
        {
            if (template == null || template.GetType() != skillType || (int)Get(template, "New_ItemID") != 1278 ||
                (int)Get(template, "Target_ItemID") != 8205100 || (string)Get(template, "Name") != "Unholy Resilience") return false;
            var groups = Values(template, "EffectTransforms");
            if (groups.Length != 1 || (string)Get(groups[0], "TransformName") != "Passive") return false;
            var effects = Values(groups[0], "Effects");
            if (effects.Length != 5 || effects.Take(4).Any(e => e.GetType().FullName != "SideLoader.SL_AffectStat") ||
                effects[4].GetType().FullName != "SideLoader.SL_AffectHealthParentOwner") return false;
            var stat = effects[1];
            if ((string)Get(stat, "Stat_Tag") != "Protection" || (float)Get(stat, "AffectQuantity") != 3f ||
                (bool)Get(stat, "IsModifier") || (float)Get(stat, "Duration") != -1f) return false;
            // Keep the author's numeric bonus; only correct the unresolved stat.
            stat.GetType().GetField("Stat_Tag").SetValue(stat, "DamageProtection");
            return true;
        }
        static void BeforeApply(object __instance)
        {
            try { if (TryRepair(__instance)) log.LogInfo("Warlock Unholy Resilience: bound the protection bonus to the native damage-protection stat."); }
            catch (Exception ex) { log.LogWarning("Warlock protection template differed from the verified definition. " + ex); }
        }
    }
}
