using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class MassaAlbaCompatibility
    {
        static ManualLogSource log;
        static FieldInfo newId, target;
        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            Harmony harmony = null;
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) return;
                string file = Path.Combine(plugins, "Schnabeldoktor-Alchemist/SideLoader/Items/-37015_Massa Alba/-37015_Massa Alba.xml");
                if (!File.Exists(file) || Hash(file) != "37f34d88d00b79ec48eaf7cb3f8c1d8ab54ec2780389c267bb9dd7a103c85a77") return;
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null || Hash(side.Location) != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052") return;
                var type = side.GetType("SideLoader.SL_Item", true);
                newId = type.GetField("New_ItemID"); target = type.GetField("Target_ItemID");
                var method = type.GetMethod("OnLateApply", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, new[] { typeof(object[]) }, null);
                if (method == null || newId == null || target == null) throw new InvalidOperationException("Unsupported item template API.");
                log = logger;
                harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.MassaAlba");
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(MassaAlbaCompatibility), "AfterTemplate"));
                logger.LogInfo("Massa Alba incomplete status exchange protection ready.");
            }
            catch (Exception ex)
            {
                if (harmony != null) harmony.UnpatchSelf();
                logger.LogWarning("Massa Alba protection inactive; original exchange retained. " + ex);
            }
        }
        internal static int Protect(Item item)
        {
            if (!item || item.ItemID != -37015 || item.GetType() != typeof(Item)) return -1;
            var groups = item.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Energized to Despirited").ToArray();
            if (groups.Length != 1) return -1;
            var effects = groups[0].GetComponents<Effect>();
            var remove = groups[0].GetComponent<RemoveStatusEffect>();
            var add = groups[0].GetComponent<AddStatusEffect>();
            if (effects.Length != 2 || !remove || !add || remove.CleanseType != RemoveStatusEffect.RemoveTypes.StatusSpecific ||
                !remove.StatusEffect || remove.StatusEffect.IdentifierName != "Energized") return -1;
            // When a content mod supplies the intended replacement, leave both
            // native effects alone. Otherwise do not remove a buff for nothing.
            if (add.Status) return 0;
            if (!remove.enabled) return 0;
            remove.enabled = false;
            return 1;
        }
        static void AfterTemplate(object __instance, object[] __0)
        {
            if (__instance == null || __0 == null || __0.Length == 0 || (int)newId.GetValue(__instance) != -37015 || (int)target.GetValue(__instance) != 4300300) return;
            int changed = Protect(__0[0] as Item);
            if (changed > 0) log.LogInfo("Massa Alba retains Energized when Dispirited is unavailable.");
            else if (changed < 0) log.LogWarning("Massa Alba exchange shape differs from the verified definition; no effects changed.");
        }
    }
}
