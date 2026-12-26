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
    internal static class ReportedStartupDataFix
    {
        private const string SpellbladeIcon = "tex_men_treeLogoSpellblade";
        private const string LastStandHash = "a0551600f28b0381dcb058a02586b73f0b51787d4f164a9af30727e0d70714f2";
        private static FieldInfo treeUid, iconName, sigil, tagName, tagUid;
        private static Func<string, bool, Tag> getTag;

        internal static void Install(ManualLogSource log)
        {
            var sideLoader = AccessTools.TypeByName("SideLoader.SL");
            if (sideLoader == null) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.ReportedStartupData");
            try
            {
                var assembly = sideLoader.Assembly;
                var tree = assembly.GetType("SideLoader.SL_SkillTree", true);
                var definition = assembly.GetType("SideLoader.SL_TagDefinition", true);
                var textures = assembly.GetType("SideLoader.SLPacks.Categories.Texture2DCategory", true);
                var find = AccessTools.DeclaredMethod(assembly.GetType("SideLoader.CustomTags", true), "GetTag",
                    new[] { typeof(string), typeof(bool) });
                getTag = (Func<string, bool, Tag>)Delegate.CreateDelegate(typeof(Func<string, bool, Tag>), find);
                treeUid = RequireField(tree, "UID", typeof(string));
                iconName = RequireField(tree, "SigilIconName", typeof(string));
                sigil = RequireField(tree, "Sigil", typeof(Sprite));
                tagName = RequireField(definition, "TagName", typeof(string));
                tagUid = RequireField(definition, "OptionalTagUID", typeof(string));
                Patch(harmony, tree, "CreateSchool", "SupplyKaziteIcon");
                Patch(harmony, definition, "CreateTag", "ReuseEquivalentTag");
                Patch(harmony, textures, "LoadTexture", "SkipIdenticalLastStandTexture");
                log.LogInfo("Kazite skill-tree icon, equivalent SideLoader tags and duplicate Last Stand texture repairs ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Reported startup data repairs could not start. " + error);
            }
        }

        private static FieldInfo RequireField(Type type, string name, Type valueType)
        {
            var field = AccessTools.DeclaredField(type, name);
            if (field == null || field.FieldType != valueType) throw new MissingFieldException(type.FullName, name);
            return field;
        }

        private static void Patch(Harmony harmony, Type type, string name, string prefix)
        {
            var method = AccessTools.DeclaredMethod(type, name);
            if (method == null) throw new MissingMethodException(type.FullName, name);
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(ReportedStartupDataFix), prefix));
        }

        private static void SupplyKaziteIcon(object __instance)
        {
            if ((string)treeUid.GetValue(__instance) != "KaziteBlademaster" ||
                (string)iconName.GetValue(__instance) != SpellbladeIcon || sigil.GetValue(__instance) as Sprite)
                return;
            var progression = Resources.Load<GameObject>("_characters/CharacterProgression");
            if (!progression) return;
            var existing = progression.GetComponentsInChildren<SkillSchool>(true)
                .Select(school => school.SchoolSigil)
                .FirstOrDefault(icon => icon && (icon.name == SpellbladeIcon ||
                    (icon.texture && icon.texture.name == SpellbladeIcon)));
            if (existing) sigil.SetValue(__instance, existing);
        }

        private static bool ReuseEquivalentTag(object __instance)
        {
            if (!TagSourceManager.Instance) return true;
            var name = (string)tagName.GetValue(__instance);
            if (string.IsNullOrEmpty(name)) return true;
            var declared = (string)tagUid.GetValue(__instance);
            Tag current = getTag(name, false);
            // An existing tag with a different explicit UID is still a
            // conflict. Preserve SideLoader's original handling and warning.
            return current == Tag.None || current.TagName != name ||
                (!string.IsNullOrEmpty(declared) && current.UID.Value != declared);
        }

        private static bool SkipIdenticalLastStandTexture(string __2, string __3, bool __4)
        {
            string file = Path.GetFileName(__3);
            if (__4 || !string.Equals(file, "lastStandEffectIcon.png", StringComparison.OrdinalIgnoreCase))
                return true;
            var local = new DirectoryInfo(__2);
            var folder = local.Parent;
            if (local.Name != "Local" || folder == null || folder.Name != "Texture2D" ||
                folder.Parent == null || folder.Parent.Name != "SideLoader" ||
                folder.Parent.Parent == null || folder.Parent.Parent.Name != "SaintDE-DragonKnight")
                return true;
            // The global file was loaded first. Verify both copies before
            // skipping the redundant local file and its Unity texture.
            return !SameLastStandFile(Path.Combine(local.FullName, file)) ||
                !SameLastStandFile(Path.Combine(folder.FullName, file));
        }

        private static bool SameLastStandFile(string path)
        {
            try
            {
                using (var stream = File.OpenRead(path))
                using (var sha = SHA256.Create())
                    return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "")
                        .Equals(LastStandHash, StringComparison.OrdinalIgnoreCase);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }
}
