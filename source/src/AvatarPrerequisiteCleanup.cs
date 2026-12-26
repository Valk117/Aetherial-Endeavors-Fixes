using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class AvatarPrerequisiteCleanup
    {
        static ManualLogSource log;
        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            string file = Path.Combine(plugins, "Serious_Himself-Avatar_SKilltrees_DE/SideLoader/Characters/AangBender.xml");
            if (!File.Exists(file)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.AvatarPrerequisite");
            try
            {
                string trainerHash = Hash(file);
                if (!DonorSceneFixes.SupportedGame(managed) || (trainerHash != "4bd07ee664aa44ac276dd09968ef38dcede0b30cf0a395df3aa2620027b87e7d"
                    && trainerHash != "3459b89827c6a7e5738eb65e26163b25965617104fefacdafd4fc5ac96c8c8aa")) throw new InvalidOperationException("Unsupported Avatar trainer definition or game.");
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null || Hash(side.Location) != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052") throw new InvalidOperationException("Unsupported SideLoader build.");
                log = logger;
                harmony.Patch(AccessTools.Method(side.GetType("SideLoader.SL_SkillTree", true), "ApplyRows", new[] { typeof(int) }), prefix: new HarmonyMethod(typeof(AvatarPrerequisiteCleanup), "BeforeRows"));
                logger.LogInfo("Avatar dangling trainer prerequisite cleanup ready.");
            }
            catch (Exception ex) { harmony.UnpatchSelf(); logger.LogWarning("Avatar trainer cleanup inactive; original tree retained. " + ex); }
        }
        static object Get(object instance, string name) { return instance.GetType().GetField(name).GetValue(instance); }
        static object Find(object tree, int rowIndex, int column)
        {
            var rows = Get(tree, "SkillRows") as IEnumerable; if (rows == null) return null;
            foreach (var row in rows)
            {
                if ((int)Get(row, "RowIndex") != rowIndex) continue;
                var slots = Get(row, "Slots") as IEnumerable; if (slots == null) return null;
                foreach (var slot in slots) if ((int)Get(slot, "ColumnIndex") == column) return slot;
            }
            return null;
        }
        internal static bool TryRepair(object tree)
        {
            if (tree == null || tree.GetType().FullName != "SideLoader.SL_SkillTree" || (string)Get(tree, "UID") != "Elemental.Master" || (string)Get(tree, "Name") != "Herr der Elemente" || Find(tree, 2, 2) != null) return false;
            var slot = Find(tree, 3, 2);
            if (slot == null || slot.GetType().FullName != "SideLoader.SL_SkillSlot" || (int)Get(slot, "SkillID") != -84013 || !(bool)Get(slot, "Breakthrough") || (int)Get(slot, "SilverCost") != 500 || (Vector2)Get(slot, "RequiredSkillSlot") != new Vector2(2, 2)) return false;
            // The missing target already leaves the native prerequisite null.
            // Remove the dangling reference without inventing a replacement gate.
            slot.GetType().GetField("RequiredSkillSlot").SetValue(slot, Vector2.zero); return true;
        }
        static void BeforeRows(object __instance)
        {
            try { if (TryRepair(__instance)) log.LogInfo("Avatar Aang: removed the breakthrough's reference to an absent prerequisite slot."); }
            catch (Exception ex) { log.LogWarning("Avatar tree differed from the verified definition; original row construction continues. " + ex); }
        }
    }
}
