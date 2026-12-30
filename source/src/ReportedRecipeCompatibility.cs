using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    // Optional integrations: no replacement content, blanket exception handler,
    // or change to recipes whose result item actually exists.
    internal static class ReportedRecipeCompatibility
    {
        static ManualLogSource log;
        static readonly Dictionary<string, int> missingBrews = new Dictionary<string, int>();
        static readonly HashSet<string> reportedBrews = new HashSet<string>();
        static readonly string[] names = { "RecipeBrewLightning.xml", "RecipeBrewPrime.xml", "RecipeBrewRunic.xml", "RecipeBrewSummoning.xml" };
        static readonly string[] uids = { "Schnabeldoktor.BrewLightning", "Schnabeldoktor.BrewPrime", "Schnabeldoktor.BrewRunic", "Schnabeldoktor.BrewConjuration" };
        static readonly int[] results = { -37053, -37055, -37054, -37052 };
        static readonly string[] hashes = {
            "7fb49100b877a56a72a5a276da3a99d5fee56de02ef1f5857ab4cbae3d26cf22",
            "f90f4eab86f42a6e14f3d44d7672444c8b939e1a35129322c76fe269bf8775e7",
            "6105da90fdf3f81ef8c06050cac6f18b1f361b277d038c08450175122b52a356",
            "fa023fb8b54ab8c43117140317144c8d3884688cb740af1a82489468d9286305"
        };
        static IEnumerable<string> Find(string directory, string name)
        {
            string[] files;
            string[] children;
            try
            {
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) yield break;
                // Enumerate the directory itself. Appending the recipe filename to
                // a deep unrelated directory can exceed Mono's Windows path limit.
                files = Directory.GetFiles(directory);
                children = Directory.GetDirectories(directory);
            }
            catch (DirectoryNotFoundException) { yield break; }
            catch (PathTooLongException) { yield break; }
            foreach (var file in files)
                if ((name == null ? names.Contains(Path.GetFileName(file), StringComparer.OrdinalIgnoreCase)
                                   : string.Equals(Path.GetFileName(file), name, StringComparison.OrdinalIgnoreCase)) &&
                    (File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0) yield return file;
            foreach (var child in children)
            {
                if (child.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) || child.EndsWith(".old", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var file in Find(child, name)) yield return file;
            }
        }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            log = logger;
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            InstallAlchemist(plugins);
            InstallTransmorphic();
        }
        static void InstallAlchemist(string plugins)
        {
            Harmony harmony = null;
            try
            {
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null) return;
                string sideHash = RuntimeFiles.Identity(side);
                if (sideHash != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052" && sideHash != "d56a937169c353096818b9a73c8c2aecce65eb2c4eb291dd79d4b717494c14ec") return;
                // Walk the profile once. Keep the duplicate-file guard per recipe.
                var candidates = Find(plugins, null).ToLookup(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < names.Length; ++i)
                {
                    var files = candidates[names[i]].ToArray();
                    if (files.Length == 1 && RuntimeFiles.Identity(files[0]) == hashes[i]) missingBrews.Add(uids[i], results[i]);
                }
                if (missingBrews.Count == 0) return;
                var type = side.GetType("SideLoader.SL_Recipe", true);
                if (type.GetField("UID").FieldType != typeof(string) || type.GetField("Results") == null)
                    throw new InvalidOperationException("Unsupported recipe template fields.");
                harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.AlchemistRecipes");
                harmony.Patch(AccessTools.Method(type, "Internal_ApplyRecipe"), prefix: new HarmonyMethod(typeof(ReportedRecipeCompatibility), "BeforeRecipe"));
                log.LogInfo("Alchemist recipe compatibility ready for " + missingBrews.Count + " verified obsolete brew definitions.");
            }
            catch (Exception ex)
            {
                if (harmony != null) harmony.UnpatchSelf();
                missingBrews.Clear();
                log.LogWarning("Alchemist recipe compatibility inactive; original registration retained. " + ex);
            }
        }
        static object Field(object value, string name) { return value.GetType().GetField(name).GetValue(value); }
        static bool BeforeRecipe(object __instance)
        {
            int id;
            var uid = Field(__instance, "UID") as string;
            if (uid == null || !missingBrews.TryGetValue(uid, out id)) return true;
            var output = Field(__instance, "Results") as IList;
            if (output == null || output.Count != 1 || output[0] == null || !Equals(Field(output[0], "ItemID"), id) || !Equals(Field(output[0], "Quantity"), 1)) return true;
            if (ResourcesPrefabManager.Instance == null || ResourcesPrefabManager.Instance.GetItemPrefab(id)) return true;
            // The original aborts on the same missing item. Avoid attempting an
            // invalid registration, without hiding any other SideLoader errors.
            if (reportedBrews.Add(uid)) log.LogInfo("Skipped obsolete Alchemist recipe " + uid + ": its output item " + id + " is not installed.");
            return false;
        }
        static void InstallTransmorphic()
        {
            Harmony harmony = null;
            try
            {
                var assembly = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "ModifAmorphic.Outward.Transmorphic");
                if (assembly == null) return;
                if (RuntimeFiles.Identity(assembly) != "9e90798c31b31e8481d56d6eaaa8f0f148c09e76522796442520df3164be55ef")
                {
                    log.LogWarning("Transmorphic recipe compatibility inactive: unrecognized DLL.");
                    return;
                }
                var method = AccessTools.Method(assembly.GetType("ModifAmorphic.Outward.Transmorphic.Enchanting.Results.EnchantPrefabs", true), "GetPlaceholderResult");
                if (method == null || !method.IsStatic || !method.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(EnchantmentRecipe), typeof(Enchantment) }))
                    throw new InvalidOperationException("Unsupported enchantment placeholder API.");
                harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.TransmorphicRecipes");
                harmony.Patch(method, transpiler: new HarmonyMethod(typeof(ReportedRecipeCompatibility), "NullSafeTags"));
                log.LogInfo("Transmorphic enchantment compatibility ready: specific trinkets with no ingredient-tag selector retain the author's fallback.");
            }
            catch (Exception ex)
            {
                if (harmony != null) harmony.UnpatchSelf();
                log.LogWarning("Transmorphic recipe compatibility inactive; original behavior retained. " + ex);
            }
        }
        static Tag ResolveTag(UidSelector<Tag> selector)
        {
            return object.ReferenceEquals(selector, null) ? Tag.None : (Tag)selector;
        }
        static IEnumerable<CodeInstruction> NullSafeTags(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var original = typeof(UidSelector<Tag>).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(m => m.Name == "op_Implicit" && m.ReturnType == typeof(Tag));
            if (code.Count(i => i.Calls(original)) != 4) throw new InvalidOperationException("Expected four trinket tag conversions.");
            var replacement = AccessTools.Method(typeof(ReportedRecipeCompatibility), "ResolveTag");
            foreach (var instruction in code)
                if (instruction.Calls(original)) { instruction.opcode = OpCodes.Call; instruction.operand = replacement; }
            return code;
        }
    }
}
