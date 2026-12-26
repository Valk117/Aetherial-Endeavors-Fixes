using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class AvatarEarthnationImpactFix
    {
        const int SkillId = -84007;
        const string DefinitionHash = "e80e144663483f897b885fe058613a02e8f1ca81dd511e527d94ed7d9d187c50";
        const string SideLoaderHash = "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052";
        static ManualLogSource log;
        static Type skillType;
        static Type affectStatType;

        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            string definition = Path.Combine(plugins,
                "Serious_Himself-Avatar_SKilltrees_DE/SideLoader/Items/-84007_Earthnation_DE/-84007_Earthnation_DE.xml");
            if (!File.Exists(definition)) return;

            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.AvatarEarthnationImpact");
            try
            {
                if (Hash(definition) != DefinitionHash) return;
                if (!DonorSceneFixes.SupportedGame(managed)) throw new InvalidOperationException("Unsupported game.");
                var sideLoader = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (sideLoader == null || Hash(sideLoader.Location) != SideLoaderHash)
                    throw new InvalidOperationException("Unsupported SideLoader build.");

                skillType = sideLoader.GetType("SideLoader.SL_Skill", true);
                affectStatType = sideLoader.GetType("SideLoader.SL_AffectStat", true);
                log = logger;
                harmony.Patch(AccessTools.DeclaredMethod(sideLoader.GetType("SideLoader.SL_Item", true), "OnLateApply"),
                    prefix: new HarmonyMethod(typeof(AvatarEarthnationImpactFix), "BeforeApply"));
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Avatar Earth Nation impact repair inactive. " + ex);
            }
        }

        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        static object Get(object instance, string field)
        {
            return instance.GetType().GetField(field).GetValue(instance);
        }

        internal static bool TryRepair(object template)
        {
            if (template == null || template.GetType() != skillType || (int)Get(template, "New_ItemID") != SkillId ||
                (int)Get(template, "Target_ItemID") != 8202000 || (string)Get(template, "Name") != "Training bei der Erdnation")
                return false;

            var groups = Get(template, "EffectTransforms") as Array;
            if (groups == null || groups.Length != 1) return false;
            var passive = groups.GetValue(0);
            if (passive == null || (string)Get(passive, "TransformName") != "Passive") return false;

            var effects = Get(passive, "Effects") as Array;
            if (effects == null) return false;
            var impact = effects.Cast<object>().Where(effect => effect != null && effect.GetType() == affectStatType &&
                (string)Get(effect, "Stat_Tag") == "Impact").ToArray();
            if (impact.Length != 1 || (float)Get(impact[0], "AffectQuantity") != 5f ||
                (bool)Get(impact[0], "IsModifier") || (float)Get(impact[0], "Duration") != -1f)
                return false;
            var tags = Get(impact[0], "Tags") as string[];
            if (tags != null && tags.Length != 0) return false;

            // Flat impact changes zero-impact status ticks into stability damage.
            // The skill describes a percentage bonus to outgoing impact.
            affectStatType.GetField("IsModifier").SetValue(impact[0], true);
            return true;
        }

        static void BeforeApply(object __instance)
        {
            try
            {
                if (TryRepair(__instance)) log.LogInfo("Avatar Earth Nation training: restored the +5% impact modifier.");
            }
            catch (Exception ex) { log.LogWarning("Avatar Earth Nation training could not be adjusted. " + ex); }
        }
    }
}
