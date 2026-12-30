using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml;

namespace ValCoopCompatibility
{
    public sealed class RepairRule
    {
        public string Id, FileName, OriginalHash, RepairedHash;
        public string PackageDirectory;
        public string[] UpgradeHashes = new string[0];
        public Dictionary<string, string> UpgradeOutputHashes;
        public string[] CompatibleHashes = new string[0];
        public Func<byte[], byte[]> Transform;
    }

    public sealed class RepairResult
    {
        public int Applied, AlreadyFixed, Unknown, Failed, Absent;
    }

    public static class RepairEngine
    {
        // Staged XML only. SessionLoader exposes these identities only after loading
        // the verified SideLoader assembly that reads the corresponding bytes.
        internal static readonly Dictionary<string, string> FileHashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public static string Hash(byte[] data)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }

        public static byte[] RepairXml(byte[] input, string before, string after)
        {
            var text = new UTF8Encoding(false, true).GetString(input);
            int start = text.IndexOf(before, StringComparison.Ordinal);
            AssemblyRepairs.Require(start >= 0 && text.IndexOf(before, start + before.Length, StringComparison.Ordinal) < 0, "Expected exactly one XML correction site.");
            var output = Encoding.UTF8.GetBytes(text.Substring(0, start) + after + text.Substring(start + before.Length));
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using (var stream = new MemoryStream(output))
            using (var reader = XmlReader.Create(stream, settings))
                while (reader.Read()) { }
            return output;
        }

        public static byte[] RepairFreeze(byte[] input)
        {
            // Support both the original release and the earlier template-only
            // correction. KnownRepairs verifies exact input/output hashes.
            if(Hash(input)=="c2133db2ebc8c894db78b7b3feb3151b2538ba82b8e8bdd5bd61850ba7b6470f")
                input=RepairXml(input,"<TargetStatusIdentifier>Freeze</TargetStatusIdentifier>","<TargetStatusIdentifier>Chill</TargetStatusIdentifier>");
            const string speed="<Stat_Tag>Speed</Stat_Tag>\r\n          <AffectQuantity>-25</AffectQuantity>\r\n          <IsModifier>";
            // Speed is a multiplier with base 1. Raw -25 produces -24;
            // native IsModifier scales -25 to -0.25 for the intended slow.
            return RepairXml(input,speed+"false</IsModifier>",speed+"true</IsModifier>");
        }

        internal static bool HasLinkInPath(string fullPath)
        {
            var current = new DirectoryInfo(fullPath);
            while (current != null)
            {
                if (current.Exists && (current.Attributes & FileAttributes.ReparsePoint) != 0) return true;
                current = current.Parent;
            }
            return false;
        }

        internal static IEnumerable<string> SafeFiles(string directory)
        {
            foreach (string file in Directory.GetFiles(directory))
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0) yield return file;
            foreach (string child in Directory.GetDirectories(directory))
            {
                if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0) continue;
                if (child.EndsWith(".old", StringComparison.OrdinalIgnoreCase) || child.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (string file in SafeFiles(child)) yield return file;
            }
        }

        internal static bool Regular(string file)
        {
            return !HasLinkInPath(Path.GetDirectoryName(file)) && File.Exists(file)
                && (File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0;
        }

        public static RepairResult Run(string pluginsDirectory, Action<string> log)
        {
            var result = new RepairResult();
            string root = Path.GetFullPath(pluginsDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            
            if (!Directory.Exists(root)) throw new DirectoryNotFoundException(root);
            if (HasLinkInPath(root)) throw new IOException("Linked plugin directories are unsupported.");
            string rootPrefix = root + Path.DirectorySeparatorChar;
            var rules = KnownRepairs.Create();
            var fileNames = new HashSet<string>(rules.Select(r => r.FileName), StringComparer.OrdinalIgnoreCase);
            var files = SafeFiles(root).Where(f => fileNames.Contains(Path.GetFileName(f))).ToArray();
            // Metadata-only dependency resolution uses this profile, never an earlier profile.
            AssemblyRepairs.ProfileReferenceDirectories = files.Where(f => string.Equals(Path.GetFileName(f), "SideLoader.dll", StringComparison.OrdinalIgnoreCase)).Select(Path.GetDirectoryName).Distinct().ToArray();
            foreach (var rule in rules)
            {
                var matches = files.Where(f => string.Equals(Path.GetFileName(f), rule.FileName, StringComparison.OrdinalIgnoreCase)).ToArray();
                bool foundTarget = false;
                foreach (string file in matches)
                {
                    try
                    {
                        string fullPath = Path.GetFullPath(file);
                        if (!fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)) throw new IOException("Target escaped the plugins directory.");
                        string relative = fullPath.Substring(rootPrefix.Length);
                        byte[] original = File.ReadAllBytes(fullPath);
                        string currentHash = Hash(original);
                        string upgradeHash = null;
                        bool alternateUpgrade = rule.UpgradeOutputHashes != null && rule.UpgradeOutputHashes.TryGetValue(currentHash, out upgradeHash);
                        string expectedHash = alternateUpgrade ? upgradeHash : rule.RepairedHash;
                        bool knownOriginal = alternateUpgrade || currentHash == rule.OriginalHash || rule.UpgradeHashes.Contains(currentHash);
                        bool alreadyRepaired = currentHash == rule.RepairedHash ||
                            (rule.UpgradeOutputHashes != null && rule.UpgradeOutputHashes.ContainsValue(currentHash));
                        bool knownFixed = alreadyRepaired || rule.CompatibleHashes.Contains(currentHash);
                        // Manager installs identify the author and package in the top-level folder.
                        // Exact file fingerprints also support manual installs in other folders.
                        if (rule.PackageDirectory != null && !knownOriginal && !knownFixed &&
                            !relative.StartsWith(rule.PackageDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                        foundTarget = true;
                        if (alreadyRepaired)
                        {
                            // A prior manual installation may have already repaired the DLL.
                            if (rule.Id == "sideloader-content")
                                SessionLoader.Register(fullPath, currentHash, currentHash, SideLoaderContent.Connect(original), true);
                            result.AlreadyFixed++;
                            log("ALREADY FIXED " + rule.Id + " | " + relative);
                            continue;
                        }
                        if (knownFixed)
                        { result.AlreadyFixed++; log("NO REPAIR NEEDED " + rule.Id + " | " + relative + " | verified alternative definition"); continue; }
                        if (!knownOriginal)
                        { result.Unknown++; log("SKIPPED UNRECOGNIZED FILE " + rule.Id + " | " + relative + " | SHA256 " + currentHash); continue; }
                        byte[] repaired = rule.Transform(original);
                        string repairedHash = Hash(repaired);
                        if (repairedHash != expectedHash) throw new InvalidOperationException("Repair output hash did not match the tested build.");
                        if (fullPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                        {
                            bool connectsXml = rule.Id == "sideloader-content";
                            if (connectsXml) repaired = SideLoaderContent.Connect(repaired);
                            SessionLoader.Register(fullPath, currentHash, repairedHash, repaired, connectsXml);
                        }
                        else if (fullPath.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                        {
                            SideLoaderContent.Add(fullPath, repaired);
                            FileHashes[fullPath] = repairedHash;
                        }
                        else throw new InvalidOperationException("Unexpected repair file type.");
                        result.Applied++;
                        log("IN MEMORY " + rule.Id + " | " + relative);
                    }
                    catch (Exception error)
                    { foundTarget = true; result.Failed++; log("FAILED " + rule.Id + " | " + error.GetType().Name + ": " + error.Message); }
                }
                if (!foundTarget) { result.Absent++; log("ABSENT " + rule.Id + " (optional target not installed)"); }
            }
            log(string.Format("SUMMARY repaired={0} alreadyFixed={1} unrecognized={2} failed={3} absent={4}", result.Applied, result.AlreadyFixed, result.Unknown, result.Failed, result.Absent));
            return result;
        }
    }
}
