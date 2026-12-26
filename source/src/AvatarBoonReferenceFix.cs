using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class AvatarBoonReferenceFix
    {
        static ManualLogSource log;
        static readonly HashSet<int> supported = new HashSet<int>();
        // These are the registered gameplay effects with the native Poison tag, excluding basic Poisoned.
        static readonly string[] MarternPoisonVariants = {
            "Poisoned +", "Food Poisoned", "Food Poisoned +", "Hallowed Marsh Poison Lvl1",
            "Hallowed Marsh Poison Lvl2", "SulphurPoison", "Plague"
        };
        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            string root = Path.Combine(plugins, "Serious_Himself-Avatar_SKilltrees_DE/SideLoader/Items");
            if (!Directory.Exists(root)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.AvatarBoonReferences");
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) throw new InvalidOperationException("Unsupported game.");
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null || Hash(side.Location) != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052")
                    throw new InvalidOperationException("Unsupported SideLoader build.");
                supported.Clear();
                Check(root, "-84009_AncientCall_DE", "b9a491649e7627437cffb340b482518c2d2fbd0c83bf3e0fabeabd50a490c4cc", -84009);
                Check(root, "-84018_torture_DE", "493dd0499b3e52131089402010bb8cb7df1679a97737ccc5dd6a4120c9996483", -84018);
                if (supported.Count == 0) throw new InvalidOperationException("No verified Avatar boon definitions found.");
                log = logger;
                harmony.Patch(AccessTools.DeclaredMethod(side.GetType("SideLoader.SL_Item", true), "OnLateApply"), prefix: new HarmonyMethod(typeof(AvatarBoonReferenceFix), "BeforeApply"));
                logger.LogInfo("Avatar missing amplified-boon reference repair ready.");
                if (supported.Contains(-84018)) InstallMarternPoisonCheck(logger);
            }
            catch (Exception ex)
            {
                supported.Clear(); harmony.UnpatchSelf();
                logger.LogWarning("Avatar boon reference repair inactive; original definitions retained. " + ex);
            }
        }
        static void InstallMarternPoisonCheck(ManualLogSource logger)
        {
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.MarternPoison");
            try
            {
                harmony.Patch(AccessTools.DeclaredMethod(typeof(StatusEffectCondition), "CheckIsValid", new[] { typeof(Character) }),
                    postfix: new HarmonyMethod(typeof(AvatarBoonReferenceFix), "AfterMarternPoisonCheck"));
                logger.LogInfo("Avatar Martern poison activation compatibility ready.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Avatar Martern poison activation compatibility inactive. " + ex);
            }
        }

        static void AfterMarternPoisonCheck(StatusEffectCondition __instance, Character __0, ref bool __result)
        {
            if (__result || !__instance || !__0 || __instance.Inverse || !__0.StatusEffectMngr ||
                !__instance.StatusEffectPrefab || __instance.StatusEffectPrefab.IdentifierName != "Poisoned") return;
            var skill = __instance.GetComponentInParent<Skill>();
            if (!skill || skill.ItemID != -84018) return;

            var statuses = __0.StatusEffectMngr;
            foreach (string variant in MarternPoisonVariants)
            {
                if (!statuses.GetStatusEffectOfName(variant)) continue;
                __result = true;
                return;
            }
        }

        static void Check(string root, string name, string expected, int id)
        {
            string file = Path.Combine(root, name + "/" + name + ".xml");
            if (File.Exists(file) && Hash(file) == expected) supported.Add(id);
        }
        static object Get(object instance, string name) { return instance.GetType().GetField(name).GetValue(instance); }
        static object[] Values(object instance, string name)
        {
            var array = Get(instance, name) as Array;
            return array == null ? new object[0] : array.Cast<object>().ToArray();
        }
        internal static bool TryRepair(object template)
        {
            if (template == null) return false;
            var idField = template.GetType().GetField("New_ItemID");
            if (idField == null) return false;
            int id = (int)idField.GetValue(template);
            if (!supported.Contains(id)) return false;
            string expectedType = id == -84009 ? "SideLoader.SL_Skill" : "SideLoader.SL_AttackSkill";
            string boon = id == -84009 ? "Mist" : "Possessed";
            if (template.GetType().FullName != expectedType || (int)Get(template, "Target_ItemID") != (id == -84009 ? 8200033 : 8201011)) return false;
            var effects = Values(template, "EffectTransforms").SelectMany(t => Values(t, "Effects"))
                .Where(e => e.GetType().FullName == "SideLoader.SL_AddBoonEffect").ToArray();
            if (effects.Length != 1 || (string)Get(effects[0], "StatusEffect") != boon || !String.IsNullOrEmpty((string)Get(effects[0], "AmplifiedEffect"))) return false;
            effects[0].GetType().GetField("AmplifiedEffect").SetValue(effects[0], boon + " Amplified");
            return true;
        }
        static void BeforeApply(object __instance)
        {
            try { if (TryRepair(__instance)) log.LogInfo("Avatar: restored the amplified boon reference on skill " + Get(__instance, "New_ItemID") + "."); }
            catch (Exception ex) { log.LogWarning("Avatar boon template differed from the verified definition. " + ex); }
        }
    }
}
