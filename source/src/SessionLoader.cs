using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace ValCoopCompatibility
{
    // Substitute only the two BepInEx plugin-loading call sites. Discovery, metadata,
    // original paths, disabled plugins and dependency ordering remain BepInEx's.
    public static class SessionLoader
    {
        sealed class Entry
        {
            public string Source, Effective;
            public byte[] Contents;
            public Assembly Instance;
            public bool ConnectsXml;
        }
        static readonly Dictionary<string, Entry> Pending =
            new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<Assembly, string> AssemblyPaths = new Dictionary<Assembly, string>();
        static readonly Dictionary<string, string> LoadedHashes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, Assembly> Loaded = new Dictionary<string, Assembly>(StringComparer.Ordinal);
        static Dictionary<string, string> locations;
        static ManualLogSource log;
        static readonly object gate = new object();
        static bool active;
        const string Owner = "Outwardz.AetherialEndeavorsFixes.SessionLoader";

        internal static void Register(string fullPath, string original, string effective, byte[] verified, bool connectsXml)
        {
            Pending.Add(fullPath, new Entry { Source = original, Effective = effective, Contents = verified, ConnectsXml = connectsXml });
        }

        internal static void Start(ManualLogSource logger)
        {
            if (active || Pending.Count == 0) return;
            log = logger;
            var core = typeof(Paths).Assembly;
            var bootstrap = core.GetType("BepInEx.Bootstrap.Chainloader", true);
            var utility = core.GetType("BepInEx.Utility", true);
            var locationsType = typeof(BepInEx.Preloader.Patching.AssemblyPatcher).Assembly.GetType(
                "BepInEx.Preloader.RuntimeFixes.UnityPatches", true);
            locations = (Dictionary<string, string>)AccessTools.Property(locationsType,"AssemblyLocations").GetValue(null,null);
            if (locations == null) throw new InvalidOperationException("No location map in this BepInEx release.");
            var harmony = new Harmony(Owner);
            try
            {
                var redirect = new HarmonyMethod(typeof(SessionLoader), "Redirect");
                harmony.Patch(AccessTools.Method(utility,"TryResolveDllAssembly",
                    new[] {typeof(AssemblyName), typeof(string), typeof(Assembly).MakeByRefType()}), transpiler: redirect);
                harmony.Patch(AccessTools.Method(bootstrap, "Start", Type.EmptyTypes), transpiler: redirect);
                var domain = AppDomain.CurrentDomain;
                domain.SetData("Outwardz.AEF.61.FileHashes",LoadedHashes);
                domain.SetData("Outwardz.AEF.61.AssemblyPaths",AssemblyPaths);
                active = true;
                log.LogInfo("Session-only loader ready for " + Pending.Count + " verified DLL paths. No plugin files replaced.");
            }
            catch { harmony.UnpatchSelf(); throw; }
        }

        static IEnumerable<CodeInstruction> Redirect(IEnumerable<CodeInstruction> instructions)
        {
            var load = typeof(Assembly).GetMethod("LoadFile",new[]{typeof(string)});
            var replacement = typeof(SessionLoader).GetMethod("LoadPlugin");
            int changes = 0;
            foreach (var inst in instructions)
            {
                // Chainloader calls directly. Utility caches a delegate to the same loader.
                if (inst.Calls(load) || (inst.opcode == System.Reflection.Emit.OpCodes.Ldftn && load.Equals(inst.operand)))
                { inst.operand = replacement; changes++; }
                yield return inst;
            }
            if (changes != 1) throw new InvalidOperationException("Unrecognized BepInEx plugin loader.");
        }

        public static Assembly LoadPlugin(string path)
        {
            Entry entry;
            if (!active || String.IsNullOrEmpty(path) || !Pending.TryGetValue(path, out entry))
                return Assembly.LoadFile(path);
            lock (gate)
            {
                if (entry.Instance != null) return entry.Instance;
                try
                {
                    if (!RepairEngine.Regular(path) || RepairEngine.Hash(File.ReadAllBytes(path)) != entry.Source)
                        throw new IOException("Plugin changed after scan.");
                    // Identical copies of the same shared helper may be present in several mods.
                    Assembly assembly;
                    if (!Loaded.TryGetValue(entry.Effective, out assembly))
                    {
                        assembly = Assembly.Load(entry.Contents);
                        Loaded[entry.Effective] = assembly;
                        AssemblyPaths[assembly] = path;
                        locations[assembly.FullName] = path;
                        log.LogInfo("Session loaded " + assembly.GetName().Name + " from " + Path.GetFileName(path));
                    }
                    if (entry.ConnectsXml)
                    {
                        // A different repaired plugin can load even if SideLoader is
                        // unsupported or falls back to disk. Publish the owner last.
                        var domain = AppDomain.CurrentDomain;
                        domain.SetData("Outwardz.AEF.61.XmlHashes", RepairEngine.FileHashes);
                        domain.SetData("Outwardz.AEF.61.ReadAllBytes", new Func<string,byte[]>(SideLoaderContent.ReadAllBytes));
                        domain.SetData("Outwardz.AEF.61.XmlOwner", assembly);
                    }
                    LoadedHashes[path] = entry.Effective;
                    entry.Instance = assembly;
                    entry.Contents = null;
                    return assembly;
                }
                catch (Exception e)
                {
                    log.LogError("Unable to load in-memory fixes for " + Path.GetFileName(path) + ". " + e.Message);
                }
            }
            return Assembly.LoadFile(path);
        }
    }
}
