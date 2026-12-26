using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class FeatherweightTagFix
    {
        static Type skillType;
        static ManualLogSource log;
        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            string file = Path.Combine(plugins, "Serious_Himself-Avatar_SKilltrees_DE/SideLoader/Items/-84025_Featherweight_DE/-84025_Featherweight_DE.xml");
            if (!File.Exists(file)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.FeatherweightTag");
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed) || Hash(file) != "dfdc49fe679f84caea47cc6aea5ca2e3777da12174145b75b2c180e70075c582") throw new InvalidOperationException("Unsupported Featherweight definition or game.");
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null || Hash(side.Location) != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052") throw new InvalidOperationException("Unsupported SideLoader build.");
                skillType = side.GetType("SideLoader.SL_Skill", true); log = logger;
                harmony.Patch(AccessTools.DeclaredMethod(side.GetType("SideLoader.SL_Item", true), "OnLateApply"), prefix: new HarmonyMethod(typeof(FeatherweightTagFix), "BeforeApply"));
                logger.LogInfo("Avatar Featherweight tag-reference cleanup ready.");
            }
            catch (Exception ex) { harmony.UnpatchSelf(); logger.LogWarning("Featherweight repair inactive; original definition retained. " + ex); }
        }
        static object Get(object instance, string name) { return instance.GetType().GetField(name).GetValue(instance); }
        static object[] Values(object instance, string name) { var a = Get(instance, name) as Array; return a == null ? new object[0] : a.Cast<object>().ToArray(); }
        internal static bool TryRepair(object template)
        {
            if (template == null || template.GetType() != skillType || (int)Get(template, "New_ItemID") != -84025 || (int)Get(template, "Target_ItemID") != 8205190 || (string)Get(template, "Name") != "Federleicht") return false;
            var groups = Values(template, "EffectTransforms");
            if (groups.Length != 1 || (string)Get(groups[0], "TransformName") != "Passive") return false;
            var effects = Values(groups[0], "Effects");
            if (effects.Length != 2 || effects.Any(e => e.GetType().FullName != "SideLoader.SL_AffectStat")) return false;
            var stat = effects[0]; var tags = Get(stat, "Tags") as string[];
            if ((string)Get(stat, "Stat_Tag") != "Detectability" || (float)Get(stat, "AffectQuantity") != -10f || !(bool)Get(stat, "IsModifier") || (float)Get(stat, "Duration") != -1f ||
                tags == null || tags.Length != 1 || tags[0] != "None" || (string)Get(effects[1], "Stat_Tag") != "VisualDetectability") return false;
            // AffectStat already excludes Tag.None when caching native filters.
            // Express that same unfiltered intent without an unresolved lookup.
            stat.GetType().GetField("Tags").SetValue(stat, new string[0]); return true;
        }
        static void BeforeApply(object __instance)
        {
            try { if (TryRepair(__instance)) log.LogInfo("Avatar Featherweight: corrected the unresolved None tag reference; native filtering behavior retained."); }
            catch (Exception ex) { log.LogWarning("Featherweight template differed from the verified definition. " + ex); }
        }
    }
}
