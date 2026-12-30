using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Logging;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ValCoopCompatibility
{
    // Only the supported SideLoader instance consults these overrides. No file-system
    // hooks are installed and the serializer's write and save paths are untouched.
    public static class SideLoaderContent
    {
        sealed class PackFolder
        {
            internal readonly List<string> Files = new List<string>();
            internal readonly List<string> Children = new List<string>();
        }

        // Populated during preloading, before SideLoader starts its worker threads.
        static readonly Dictionary<string, byte[]> overrides =
            new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, PackFolder> folders =
            new Dictionary<string, PackFolder>(StringComparer.OrdinalIgnoreCase);

        internal static void Prepare(string plugins, ManualLogSource log)
        {
            try { KazitePackRepair.Run(plugins, log); }
            catch (Exception e) { log.LogWarning("KaziteBlademaster content check failed: " + e.Message); }
            try { LokisBackpackPackRepair.Run(plugins, log); }
            catch (Exception e) { log.LogWarning("Loki's Backpack Enchantments content check failed: " + e.Message); }
        }

        internal static void Add(string absolutePath, byte[] verifiedOutput)
        {
            overrides[Path.GetFullPath(absolutePath)] = verifiedOutput;
        }

        // Reconstruct a verified, flattened pack as a read-only tree in RAM.
        // The manager's original files stay in place. No temp folder survives exit.
        internal static void Mount(string root, IDictionary<string, byte[]> files)
        {
            root = Path.GetFullPath(root);
            if (File.Exists(root) || Directory.Exists(root) || folders.ContainsKey(root))
                throw new IOException("A SideLoader folder is already present.");
            var paths = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var tree = new Dictionary<string, PackFolder>(StringComparer.OrdinalIgnoreCase);
            tree.Add(root, new PackFolder());
            foreach (var entry in files)
            {
                string path = Path.GetFullPath(Path.Combine(root, entry.Key));
                if (!path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Invalid relative path in SideLoader content.");
                paths.Add(path, entry.Value);
                string parent = Path.GetDirectoryName(path);
                if (!tree.ContainsKey(parent)) tree.Add(parent, new PackFolder());
                tree[parent].Files.Add(path);
                while (!String.Equals(parent, root, StringComparison.OrdinalIgnoreCase))
                {
                    string child = parent;
                    parent = Path.GetDirectoryName(child);
                    if (!tree.ContainsKey(parent)) tree.Add(parent, new PackFolder());
                    if (tree[parent].Children.Contains(child)) break;
                    tree[parent].Children.Add(child);
                }
            }
            foreach (var entry in tree) folders.Add(entry.Key, entry.Value);
            foreach (var entry in paths) overrides.Add(entry.Key, entry.Value);
        }

        // Mounted packs and intact installations take the same path for XML corrections.
        internal static byte[] Original(string path)
        {
            byte[] bytes;
            if (overrides.TryGetValue(Path.GetFullPath(path), out bytes)) return bytes;
            return RepairEngine.Regular(path) ? File.ReadAllBytes(path) : null;
        }

        internal static void AddSpecial(string path, byte[] bytes, string expected, ManualLogSource log)
        {
            string hash = RepairEngine.Hash(bytes);
            if (hash != expected) throw new IOException("Unexpected content for " + Path.GetFileName(path));
            string full = Path.GetFullPath(path);
            Add(full, bytes);
            RepairEngine.FileHashes[full] = hash;
            log.LogInfo("Using corrected SideLoader content in memory for " + Path.GetFileName(path) + ".");
        }

        static string Key(string path)
        {
            if (String.IsNullOrEmpty(path)) return String.Empty;
            try { return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar); }
            catch (ArgumentException) { return String.Empty; }
            catch (NotSupportedException) { return String.Empty; }
            catch (PathTooLongException) { return String.Empty; }
        }

        public static bool DirectoryExists(string path)
        {
            return folders.ContainsKey(Key(path)) || Directory.Exists(path);
        }

        public static string[] GetFiles(string path)
        {
            PackFolder folder;
            return folders.TryGetValue(Key(path), out folder) ? folder.Files.ToArray() : Directory.GetFiles(path);
        }

        public static string[] GetDirectories(string path)
        {
            PackFolder folder;
            return folders.TryGetValue(Key(path), out folder) ? folder.Children.ToArray() : Directory.GetDirectories(path);
        }

        public static bool FileExists(string path)
        {
            return overrides.ContainsKey(Key(path)) || File.Exists(path);
        }

        public static byte[] ReadAllBytes(string path)
        {
            byte[] bytes;
            return overrides.TryGetValue(Key(path), out bytes) ? (byte[])bytes.Clone() : File.ReadAllBytes(path);
        }

        public static Stream OpenRead(string path)
        {
            byte[] bytes;
            if (overrides.TryGetValue(Key(path), out bytes)) return new MemoryStream(bytes, false);
            return File.OpenRead(path);
        }

        public static string ReadAllText(string path)
        {
            using (var reader = new StreamReader(OpenRead(path))) return reader.ReadToEnd();
        }

        // Called after the existing SideLoader content transform has passed its hash
        // check. Bind only the specific file reads used for pack discovery, XML
        // deserialization and Kazite textures. Never redirect save-game I/O.
        internal static byte[] Connect(byte[] verifiedSideLoaderDll)
        {
            using (var resolver = new DefaultAssemblyResolver())
            using (var input = new MemoryStream(verifiedSideLoaderDll, false))
            using (var output = new MemoryStream())
            {
                foreach (var path in AssemblyRepairs.ReferenceDirectories.Concat(AssemblyRepairs.ProfileReferenceDirectories).Distinct())
                    resolver.AddSearchDirectory(path);
                using (var assembly = AssemblyDefinition.ReadAssembly(input, new ReaderParameters { AssemblyResolver = resolver }))
                {
                    var module = assembly.MainModule;
                    if (assembly.Name.Name != "SideLoader") throw new InvalidOperationException("Expected SideLoader.");
                    Redirect(module, "SideLoader.SLPacks.SLPackManager", "LoadBaseSLPacks", 6);
                    Redirect(module, "SideLoader.SLPack", "DirectoryExists", 1);
                    Redirect(module, "SideLoader.SLPack", "FileExists", 1);
                    Redirect(module, "SideLoader.SLPack", "GetDirectories", 1);
                    Redirect(module, "SideLoader.SLPack", "GetFiles", 1);
                    Redirect(module, "SideLoader.SLPack", "LoadTexture2D", 1);
                    Redirect(module, "SideLoader.CustomTextures", "LoadTexture", 2);
                    Redirect(module, "SideLoader.Serializer", "GetBaseTypeOfXmlDocument", 1);
                    Redirect(module, "SideLoader.Serializer", "LoadFromXml", 2);
                    assembly.Write(output, new WriterParameters {
                        Timestamp = BitConverter.ToUInt32(verifiedSideLoaderDll, BitConverter.ToInt32(verifiedSideLoaderDll, 0x3c) + 8)
                    });
                }
                return output.ToArray();
            }
        }

        static void Redirect(ModuleDefinition module, string owner, string name, int expected)
        {
            int count = 0;
            foreach (var method in module.GetType(owner).Methods.Where(m => m.Name == name && m.HasBody))
            {
                foreach (var instruction in method.Body.Instructions)
                {
                    var target = instruction.Operand as MethodReference;
                    if (instruction.OpCode != OpCodes.Call || target == null || target.Parameters.Count != 1 ||
                        target.Parameters[0].ParameterType.FullName != "System.String") continue;
                    string replacement;
                    switch (target.DeclaringType.FullName + "." + target.Name)
                    {
                        case "System.IO.Directory.Exists": replacement = "DirectoryExists"; break;
                        case "System.IO.Directory.GetDirectories":
                            if (name != "GetDirectories") continue; // legacy directories
                            replacement = "GetDirectories"; break;
                        case "System.IO.Directory.GetFiles": replacement = "GetFiles"; break;
                        case "System.IO.File.Exists": replacement = "FileExists"; break;
                        case "System.IO.File.ReadAllBytes": replacement = "ReadAllBytes"; break;
                        case "System.IO.File.ReadAllText": replacement = "ReadAllText"; break;
                        case "System.IO.File.OpenRead":
                            // Both serializer overloads pass their one local to Stream-based
                            // readers. Widen that local so a MemoryStream is also valid.
                            var local = method.Body.Variables.Single(v => v.VariableType.FullName == "System.IO.FileStream");
                            local.VariableType = module.ImportReference(typeof(Stream));
                            replacement = "OpenRead";
                            break;
                        default: continue;
                    }
                    instruction.Operand = module.ImportReference(typeof(SideLoaderContent).GetMethod(replacement));
                    count++;
                }
            }
            if (count != expected) throw new InvalidOperationException("Unexpected SideLoader calls in " + owner + "." + name);
        }
    }
}
