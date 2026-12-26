using System;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx.Logging;

namespace ValCoopCompatibility
{
    internal static class KazitePackRepair
    {
        const string PackageName = "saifa-KaziteBlademaster";
        const string ManifestHash = "708cf7bbca8a195ad6704053a12dfbe7c1c2a7fa65a1ce82453870696045e1e8";
        const string OriginalTreeHash = "d13c63ebebac98702ada4ecab2b278ebc2908fa9ab3183ce47f39b2666411ef7";
        const string Trainer = "Amba Tukam.xml";
        const string TrainerHash = "04d5d21995ccc9d69a3137dd477ad0fcb9a27ebdad9e78de89b1bbd8a25edac3";
        const string PoisonRecipeHash = "c78d72a713b08beb1b097401fe384470f64c0a349dbe7e8bb588895a745ecf86";
        const string PoisonScrollHash = "527f0ced2dca01419bc53e58ceedfd4c087faccc3f6328084d63eeded1b70669";
        const string DispersionHash = "4947605e8f78e4d6e14d7df98dac597a643ce6565adaefbe74dbabea0fbfd1d7";

        internal static void Run(string plugins, string state, ManualLogSource log)
        {
            string package = Path.Combine(plugins, PackageName);
            string manifest = Path.Combine(package, "manifest.json");
            if (!Matches(manifest, ManifestHash) || RepairEngine.HasLinkInPath(package)) return;

            string installed = Path.Combine(package, "SideLoader");
            if (Directory.Exists(installed))
            {
                RepairFiles(installed, Path.Combine(state, PackageName + "-1.2.3"), log);
                return;
            }

            // The loader should only reconstruct an enabled installation of this release.
            if (!Matches(Path.Combine(package, Trainer), TrainerHash)) return;
            string cached = FindCachedTree(plugins);
            if (cached == null)
            {
                log.LogWarning("KaziteBlademaster 1.2.3 is flattened, and its original SideLoader folders are missing from the mod-manager cache.");
                return;
            }
            string stage = Path.Combine(package, ".ae-kazite-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".disabled");
            Directory.CreateDirectory(stage);
            try
            {
                foreach (string file in RepairEngine.SafeFiles(cached))
                {
                    string destination = Path.Combine(stage, Relative(cached, file));
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    File.Copy(file, destination);
                }
                if (TreeHash(stage) != OriginalTreeHash)
                    throw new IOException("The cached KaziteBlademaster folder changed during the copy.");
                RepairFiles(stage, null, log);
                Directory.Move(stage, installed);
                log.LogInfo("Restored KaziteBlademaster 1.2.3 SideLoader folders from the original local cache.");
            }
            finally
            {
                if (Directory.Exists(stage)) Directory.Delete(stage, true);
            }
        }

        static bool Matches(string file, string expected)
        {
            return File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0 &&
                RepairEngine.Hash(File.ReadAllBytes(file)) == expected;
        }

        static string Relative(string root, string file)
        {
            return file.Substring(root.Length + 1).Replace(Path.DirectorySeparatorChar, '/');
        }

        static string TreeHash(string root)
        {
            string index = string.Concat(RepairEngine.SafeFiles(root)
                .OrderBy(file => Relative(root, file), StringComparer.Ordinal)
                .Select(file => Relative(root, file) + "\t" + RepairEngine.Hash(File.ReadAllBytes(file)) + "\n"));
            return RepairEngine.Hash(Encoding.UTF8.GetBytes(index));
        }

        static string FindCachedTree(string plugins)
        {
            var profile = Directory.GetParent(plugins).Parent;
            var profiles = profile == null ? null : profile.Parent;
            if (profiles != null && profiles.Parent != null &&
                string.Equals(profiles.Name, "profiles", StringComparison.OrdinalIgnoreCase))
            {
                string sibling = CachedTree(Path.Combine(profiles.Parent.FullName, "cache"));
                if (sibling != null) return sibling;
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var defaultCache = Path.Combine(appData, "r2modmanPlus-local", "OutwardDe", "cache");
            return CachedTree(defaultCache);
        }

        static string CachedTree(string cache)
        {
            string version = Path.Combine(cache, PackageName, "1.2.3");
            string tree = Path.Combine(version, "SideLoader");
            return Directory.Exists(tree) && !RepairEngine.HasLinkInPath(tree) &&
                Matches(Path.Combine(version, "manifest.json"), ManifestHash) && TreeHash(tree) == OriginalTreeHash ? tree : null;
        }

        static void RepairFiles(string root, string backupRoot, ManualLogSource log)
        {
            if (RepairEngine.HasLinkInPath(root)) return;
            Replace(root, backupRoot, "Characters/" + Trainer, TrainerHash, RepairTrainer, log);
            Replace(root, backupRoot, "Recipes/Untitled Recipe_2.xml", PoisonRecipeHash, RepairPoisonRecipe, log);
            Replace(root, backupRoot, "Items/-100008 poison kunai recipe/-100008_Crafting_ poison Kunai.xml",
                PoisonScrollHash, bytes => RepairEngine.RepairXml(bytes, "<RecipeUID>ToxKunai</RecipeUID>", "<RecipeUID>Kunaitox</RecipeUID>"), log);
            Replace(root, backupRoot, "Items/-100005 smashing dispersion/-77782 smashing dispersion.xml",
                DispersionHash, RepairDispersion, log);
        }

        static void Replace(string root, string backupRoot, string relative, string hash,
            Func<byte[], byte[]> transform, ManualLogSource log)
        {
            string file = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            if (!Matches(file, hash) || RepairEngine.HasLinkInPath(Path.GetDirectoryName(file))) return;
            byte[] original = File.ReadAllBytes(file);
            if (RepairEngine.Hash(original) != hash) throw new IOException("KaziteBlademaster file changed during repair: " + relative);
            byte[] repaired = transform(original);
            if (backupRoot != null)
            {
                string backup = Path.Combine(backupRoot, relative.Replace('/', Path.DirectorySeparatorChar));
                if (RepairEngine.HasLinkInPath(Path.GetDirectoryName(backup)))
                    throw new IOException("KaziteBlademaster backup path contains a link.");
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                if (!File.Exists(backup)) RepairEngine.WriteAtomic(backup, original);
                else if (!Matches(backup, hash)) throw new IOException("KaziteBlademaster backup changed: " + relative);
            }
            if (!Matches(file, hash)) throw new IOException("KaziteBlademaster file changed before replacement: " + relative);
            RepairEngine.WriteAtomic(file, repaired);
            log.LogInfo("Repaired KaziteBlademaster " + relative + ".");
        }

        static byte[] RepairTrainer(byte[] original)
        {
            var bytes = RepairEngine.RepairXml(original, "<SkillID>100001</SkillID>", "<SkillID>-77787</SkillID>");
            bytes = RepairEngine.RepairXml(bytes, "<SkillID>-</SkillID>100005", "<SkillID>-100005</SkillID>");
            // The two advanced choices share the Kazite Training breakthrough in row 3, column 1.
            return RepairEngine.RepairXml(bytes, "<x>2</x>\r\n              <y>2</y>",
                "<x>3</x>\r\n              <y>1</y>");
        }

        static byte[] RepairPoisonRecipe(byte[] original)
        {
            return RepairEngine.RepairXml(original,
                "<Results />\r\n<ItemQty>\r\n      <ItemID>-100009</ItemID>\r\n      <Quantity>5</Quantity>\r\n    </ItemQty>",
                "<Results>\r\n    <ItemQty>\r\n      <ItemID>-100009</ItemID>\r\n      <Quantity>5</Quantity>\r\n    </ItemQty>\r\n  </Results>");
        }

        static byte[] RepairDispersion(byte[] original)
        {
            const string emptyEffect =
                "                <SL_Effect xsi:type=\"SL_AddStatusEffectBuildUp\">\r\n" +
                "                  <Delay>0</Delay>\r\n" +
                "                  <SyncType>OwnerSync</SyncType>\r\n" +
                "                  <OverrideCategory>None</OverrideCategory>\r\n" +
                "                  <StatusEffect />\r\n" +
                "                  <Buildup>0</Buildup>\r\n" +
                "                  <BuildUpMultiplier>1</BuildUpMultiplier>\r\n" +
                "                  <BypassCounter>false</BypassCounter>\r\n" +
                "                  <AffectController>false</AffectController>\r\n" +
                "                </SL_Effect>\r\n";
            return RepairEngine.RepairXml(original, emptyEffect, "");
        }
    }
}
