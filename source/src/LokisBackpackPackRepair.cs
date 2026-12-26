using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx.Logging;

namespace ValCoopCompatibility
{
    internal static class LokisBackpackPackRepair
    {
        const string Package = "Outward_Modding-Lokis_Backpack_Enchantments";
        const string ManifestHash = "449dbb9afb0440a5e5ce08600825f72ee753df8e1ed6724790cf406f8e308ab5";
        const string TreeHash = "f6edcf32883711f898cccc2a949e0757c123ca366145d6e70cd633fefba09a4e";
        const string MerchantBalanceHash = "fd5ff8f8481eae44b9bbb4d1f5bc0b87007ead5093b637ebde2dafcb1fd380b9";
        const string MerchantBalanceFile = "-86004_ Merchant's Balance.xml";
        const int ExpectedFiles = 63;

        internal static void Run(string plugins, string state, ManualLogSource log)
        {
            string package = Path.Combine(plugins, Package);
            if (!Directory.Exists(package) || RepairEngine.HasLinkInPath(package)) return;

            string manifest = Path.Combine(package, "manifest.json");
            if (!IsRegularFile(manifest) ||
                RepairEngine.Hash(File.ReadAllBytes(manifest)) != ManifestHash) return;

            string installed = Path.Combine(package, "SideLoader");
            if (!Directory.Exists(installed) && !File.Exists(installed))
                RestoreFolders(package, installed, log);

            RepairMerchantsBalance(installed, state, log);
        }

        static void RestoreFolders(string package, string installed, ManualLogSource log)
        {
            string packManifest = Path.Combine(package, "manifest.txt");
            if (!IsRegularFile(packManifest)) return;

            var contents = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
            contents.Add("manifest.txt", File.ReadAllBytes(packManifest));
            foreach (string file in Directory.GetFiles(package, "*.xml", SearchOption.TopDirectoryOnly))
            {
                if (!IsRegularFile(file)) continue;
                string name = Path.GetFileName(file);
                string directory = ContentFolder(name);
                if (directory != null) contents.Add(directory + "/" + name, File.ReadAllBytes(file));
            }

            var index = new StringBuilder();
            foreach (var file in contents)
                index.Append(file.Key).Append('\t').Append(RepairEngine.Hash(file.Value)).Append('\n');

            if (contents.Count != ExpectedFiles || RepairEngine.Hash(Encoding.UTF8.GetBytes(index.ToString())) != TreeHash)
            {
                log.LogWarning("Loki's Backpack Enchantments 1.0.4 installation is missing its SideLoader folder and the original files could not be verified.");
                return;
            }

            string stage = Path.Combine(package, ".ae-loki-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".disabled");
            Directory.CreateDirectory(stage);
            try
            {
                foreach (var file in contents)
                {
                    string destination = Path.Combine(stage, file.Key.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    File.WriteAllBytes(destination, file.Value);
                }
                Directory.Move(stage, installed);
                log.LogInfo("Restored the original SideLoader folders for Loki's Backpack Enchantments 1.0.4.");
            }
            finally
            {
                if (Directory.Exists(stage)) Directory.Delete(stage, true);
            }
        }

        static void RepairMerchantsBalance(string installed, string state, ManualLogSource log)
        {
            string file = Path.Combine(Path.Combine(installed, "Enchantments"), MerchantBalanceFile);
            if (!IsRegularFile(file) || RepairEngine.HasLinkInPath(Path.GetDirectoryName(file))) return;
            byte[] original = File.ReadAllBytes(file);
            if (RepairEngine.Hash(original) != MerchantBalanceHash) return;

            var xml = new System.Xml.XmlDocument { XmlResolver = null };
            using (var stream = new MemoryStream(original))
            using (var reader = System.Xml.XmlReader.Create(stream, new System.Xml.XmlReaderSettings
            {
                DtdProcessing = System.Xml.DtdProcessing.Prohibit,
                XmlResolver = null
            }))
                xml.Load(reader);

            var enchantment = xml.DocumentElement;
            enchantment.SelectSingleNode("Effects").RemoveAll();
            var movement = xml.CreateElement("StatModification");
            movement.InnerXml = "<Stat>MovementSpeed</Stat><Type>Modifier</Type><Value>8</Value>";
            enchantment.SelectSingleNode("StatModifications").AppendChild(movement);

            byte[] repaired;
            using (var output = new MemoryStream())
            {
                xml.Save(output);
                repaired = output.ToArray();
            }

            string backupFolder = Path.Combine(state, Package + "-1.0.4");
            if (RepairEngine.HasLinkInPath(backupFolder))
                throw new IOException("Loki backup path contains a link.");
            Directory.CreateDirectory(backupFolder);
            string backup = Path.Combine(backupFolder, MerchantBalanceFile);
            if (!File.Exists(backup)) RepairEngine.WriteAtomic(backup, original);
            else if (!IsRegularFile(backup) || RepairEngine.Hash(File.ReadAllBytes(backup)) != MerchantBalanceHash)
                throw new IOException("Loki backup failed its hash check.");
            if (!IsRegularFile(file) || RepairEngine.Hash(File.ReadAllBytes(file)) != MerchantBalanceHash)
                throw new IOException("Merchant's Balance changed during repair.");
            RepairEngine.WriteAtomic(file, repaired);
            log.LogInfo("Repaired the movement penalty modifier for Loki's Merchant's Balance.");
        }

        static bool IsRegularFile(string file)
        {
            return File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0;
        }

        static string ContentFolder(string name)
        {
            if (Regex.IsMatch(name, @"^-860[0-9]{2}_ .+\.xml$")) return "Enchantments";
            if (Regex.IsMatch(name, @"^-861[0-9]{2}_Enchanting_ .+\.xml$")) return "Items";
            if (name.EndsWith(" Enchants Drop.xml", StringComparison.Ordinal)) return "DropTables";
            if (name.EndsWith(" Enchants Source.xml", StringComparison.Ordinal)) return "ItemSources";
            return null;
        }
    }
}
