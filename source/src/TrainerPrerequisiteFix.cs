using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class TrainerPrerequisiteFix
    {
        static bool ice, fire, crusader, martial;
        static ManualLogSource log;
        static bool ActiveDirectory(string path)
        {
            var name = Path.GetFileName(path);
            if (name.Equals("backup", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("backups", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".backup", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".old", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)) return false;
            return Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0;
        }
        static bool FileMatches(string plugins, string name, params string[] hashes)
        {
            try
            {
                for (var root = new DirectoryInfo(plugins); root != null; root = root.Parent)
                    if (!root.Exists || (root.Attributes & FileAttributes.ReparsePoint) != 0) return false;

                // SideLoader reads Characters and its immediate subfolders. A backup elsewhere
                // in the profile must never qualify a different version of a trainer.
                string match = null;
                foreach (var pack in Directory.GetDirectories(plugins))
                {
                    if (!ActiveDirectory(pack)) continue;
                    var sideLoader = Path.Combine(pack, "SideLoader");
                    if (!ActiveDirectory(sideLoader)) continue;
                    var characters = Path.Combine(sideLoader, "Characters");
                    if (!ActiveDirectory(characters)) continue;
                    foreach (var folder in new[] { characters }.Concat(Directory.GetDirectories(characters)))
                    {
                        if (!ActiveDirectory(folder)) continue;
                        var file = Path.Combine(folder, name);
                        if (!File.Exists(file) || (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) continue;
                        if (match != null) return false;
                        match = file;
                    }
                }
                return match != null && hashes.Contains(RuntimeFiles.Identity(match));
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
        static bool AssemblyMatches(string name, string hash)
        {
            var a = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(x => x.GetName().Name == name);
            return a != null && RuntimeFiles.Identity(a) == hash;
        }
        internal static void Install(string plugins, ManualLogSource logger)
        {
            Harmony harmony = null;
            try
            {
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null) return;
                var hash = RuntimeFiles.Identity(side);
                if (hash != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052" && hash != "d56a937169c353096818b9a73c8c2aecce65eb2c4eb291dd79d4b717494c14ec") return;
                ice = FileMatches(plugins, "Mark.xml", "46ff99565271c5d644cab3dcf1b5b7e6a9d04dbc994e79f6175b72ed1ab60adc");
                // The preloader can correct Ralph's idle pose before this check.
                fire = FileMatches(plugins, "Ralph.xml",
                    "d269f533fcefcd91c4c4418ac7c2ffd83c64bd71b18a2e048f1dc24dfd730ed3",
                    "ebb2ea812f776c492706b7d15ed5f2bc4d60784d6c7c6ce6affc0962e9c86dba");
                crusader = AssemblyMatches("Crusader", "dc4f1dedbc77f5dbb6a72c855e5af5510e2c68516d2d58c1cebaece9c20243cb");
                martial = AssemblyMatches("MartialArtist", "b015adfd33eff9416ee7eebcf1aed88c070d88b6bf62fa6b3286051a140a2521");
                if (!ice && !fire && !crusader && !martial) return;
                log = logger;
                var method = side.GetType("SideLoader.SL_SkillTree", true).GetMethod("ApplyRows", new[] { typeof(int) });
                if (method == null) throw new InvalidOperationException("Skill-tree API differs from the verified build.");
                harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.TrainerPrerequisites");
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(TrainerPrerequisiteFix), "BeforeRows"));
                logger.LogInfo("Trainer prerequisite corrections ready: Ice Mage=" + ice + ", Fire Mage=" + fire + ", Crusader=" + crusader + ", Martial Artist=" + martial + ". Other definitions are unchanged.");
            }
            catch (Exception ex)
            {
                if (harmony != null) harmony.UnpatchSelf();
                logger.LogWarning("Trainer prerequisite corrections inactive; original definitions retained. " + ex);
            }
        }
        static object Read(object value, string name)
        {
            if (value == null) return null;
            var field = value.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
            return field == null ? null : field.GetValue(value);
        }
        static int Id(object slot) { var value = Read(slot, "SkillID"); return value is int ? (int)value : 0; }
        static object Find(object tree, int rowIndex, int column)
        {
            var rows = Read(tree, "SkillRows") as IEnumerable;
            if (rows == null) return null;
            foreach (var row in rows)
            {
                if (!Equals(Read(row, "RowIndex"), rowIndex)) continue;
                var slots = Read(row, "Slots") as IEnumerable;
                if (slots != null) foreach (var slot in slots) if (Equals(Read(slot, "ColumnIndex"), column)) return slot;
            }
            return null;
        }
        static int Change(object slot, int id, Vector2 before, Vector2 after)
        {
            if (slot == null || (id != 0 && Id(slot) != id)) return 0;
            var field = slot.GetType().GetField("RequiredSkillSlot", BindingFlags.Public | BindingFlags.Instance);
            if (field == null || field.FieldType != typeof(Vector2) || !((Vector2)field.GetValue(slot)).Equals(before)) return 0;
            field.SetValue(slot, after);
            return 1;
        }
        internal static int Correct(object tree, string kind)
        {
            int changed = 0;
            if (kind == "ice" || kind == "fire")
            {
                bool isIce = kind == "ice";
                var breakthrough = Find(tree, 2, 2);
                if (Id(breakthrough) != (isIce ? -56004 : -56005) || !Equals(Read(breakthrough, "Breakthrough"), true)) return 0;
                if (isIce && Find(tree, 1, 2) == null)
                    changed += Change(breakthrough, -56004, new Vector2(1, 2), Vector2.zero);
                changed += Change(Find(tree, 3, 3), isIce ? -56006 : -56021, new Vector2(2, 0), new Vector2(2, 2));
                changed += Change(Find(tree, 3, 1), isIce ? -56007 : -56020, new Vector2(2, 0), new Vector2(2, 2));
            }
            else if (kind == "crusader" && Find(tree, 1, 2) == null)
                changed += Change(Find(tree, 2, 1), 2502026, new Vector2(1, 2), Vector2.zero);
            else if (kind == "martial" && Find(tree, 3, 2) == null)
            {
                var fork = Find(tree, 2, 2);
                var first = Read(fork, "Choice1"); var second = Read(fork, "Choice2");
                if (Id(first) != 2502033 || Id(second) != 2502032) return 0;
                changed += Change(fork, 0, new Vector2(3, 2), Vector2.zero);
                changed += Change(first, 2502033, new Vector2(3, 2), Vector2.zero);
                changed += Change(second, 2502032, new Vector2(3, 2), Vector2.zero);
            }
            return changed;
        }
        static void BeforeRows(object __instance)
        {
            try
            {
                string name = Read(__instance, "Name") as string;
                string uid = Read(__instance, "UID") as string;
                string kind = ice && name == "MageIce" && uid == "com.marcus.imtree" ? "ice" :
                    fire && name == "FireMage" && uid == "com.marcus.firetree" ? "fire" :
                    crusader && name == "Crusader" && uid == "Crusader" ? "crusader" :
                    martial && name == "Martial Artist" && uid == "Martial Artist" ? "martial" : null;
                if (kind == null) return;
                int changed = Correct(__instance, kind);
                if (changed > 0 && log != null) log.LogInfo("Corrected " + changed + " invalid prerequisite coordinate(s) in " + name + "; skills, costs and breakthrough flags are unchanged.");
            }
            catch (Exception ex) { if (log != null) log.LogWarning("Trainer prerequisite check could not finish; original tree construction continues. " + ex); }
        }
    }
}
