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
        public const string StateFolder = "ValCoopCompatibility";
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

        internal static void WriteAtomic(string target, byte[] bytes)
        {
            // Keep the temporary filename short: r2modman already nests some XML
            // paths near the legacy Windows path-length limit.
            string temporary = Path.Combine(Path.GetDirectoryName(target), ".vcp-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp");
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
                if (File.Exists(target)) File.Replace(temporary, target, null);
                else File.Move(temporary, target);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        public static RepairResult Run(string pluginsDirectory, string stateDirectory, bool dryRun, Action<string> log)
        {
            var result = new RepairResult();
            string root = Path.GetFullPath(pluginsDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string state = Path.GetFullPath(stateDirectory);
            if (!Directory.Exists(root)) throw new DirectoryNotFoundException(root);
            if (HasLinkInPath(root) || HasLinkInPath(state)) throw new IOException("Linked profile/state directories are not supported by this repair package.");
            string rootPrefix = root + Path.DirectorySeparatorChar;
            string journalPath = Path.Combine(state, "repairs.tsv");
            if (File.Exists(journalPath) && (File.GetAttributes(journalPath) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked repair journal is not supported.");
            var journal = File.Exists(journalPath) ? File.ReadAllLines(journalPath).ToList() : new List<string>();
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
                        { result.AlreadyFixed++; log("ALREADY FIXED " + rule.Id + " | " + relative); continue; }
                        if (knownFixed)
                        { result.AlreadyFixed++; log("NO REPAIR NEEDED " + rule.Id + " | " + relative + " | verified alternative definition"); continue; }
                        if (!knownOriginal)
                        { result.Unknown++; log("SKIPPED UNRECOGNIZED FILE " + rule.Id + " | " + relative + " | SHA256 " + currentHash); continue; }
                        byte[] repaired = rule.Transform(original);
                        string repairedHash = Hash(repaired);
                        if (repairedHash != expectedHash) throw new InvalidOperationException("Repair output hash did not match the tested build.");
                        if (dryRun) { log("WOULD REPAIR " + rule.Id + " | " + relative); continue; }
                        Directory.CreateDirectory(state);
                        string backup = Path.Combine(state, currentHash + ".original");
                        if (File.Exists(backup))
                        {
                            if ((File.GetAttributes(backup) & FileAttributes.ReparsePoint) != 0 || Hash(File.ReadAllBytes(backup)) != currentHash)
                                throw new IOException("Backup is linked or failed its hash check.");
                        }
                        else WriteAtomic(backup, original);
                        string encodedPath = Convert.ToBase64String(Encoding.UTF8.GetBytes(relative));
                        string restoreHash = currentHash;
                        // Extend an existing repair record during an upgrade so
                        // Restore-Originals still returns the pre-0.1.0 file.
                        for (int j=0;j<journal.Count;j++)
                        {
                            var old=journal[j].Split('\t');
                            if(old.Length!=4 || old[3]!=encodedPath || (old[2]!=currentHash && old[2]!=repairedHash))continue;
                            string firstBackup=Path.Combine(state,old[1]+".original");
                            if(old[1].Length==64 && old[1].All(c=>"0123456789abcdef".Contains(c)) && File.Exists(firstBackup) &&
                                (File.GetAttributes(firstBackup)&FileAttributes.ReparsePoint)==0 && Hash(File.ReadAllBytes(firstBackup))==old[1])
                            {
                                if(restoreHash==currentHash || old[1]==rule.OriginalHash)restoreHash=old[1];
                                journal.RemoveAt(j--);
                            }
                        }
                        string record = rule.Id + "\t" + restoreHash + "\t" + repairedHash + "\t" + encodedPath;
                        if (!journal.Contains(record))
                        {
                            journal.Add(record);
                            WriteAtomic(journalPath, new UTF8Encoding(false).GetBytes(string.Join("\n", journal.ToArray()) + "\n"));
                        }
                        // Refuse an edit if another process changed the target while we prepared it.
                        if (Hash(File.ReadAllBytes(fullPath)) != currentHash) throw new IOException("Target changed during repair.");
                        WriteAtomic(fullPath, repaired);
                        result.Applied++;
                        log("REPAIRED " + rule.Id + " | " + relative);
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
