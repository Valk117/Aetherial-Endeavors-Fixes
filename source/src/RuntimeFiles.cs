using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    // The preloader publishes a compatibility identity only for a verified
    // transformation. Never infer a supported version from the name alone.
    // For unmodified packages and legacy installs, verify the file as before.
    internal static class RuntimeFiles
    {
        const string Prefix = "Outwardz.AEF.61.";

        internal static string SourcePath(Assembly assembly)
        {
            string path;
            var paths = AppDomain.CurrentDomain.GetData(Prefix + "AssemblyPaths") as IDictionary<Assembly, string>;
            if (paths != null && paths.TryGetValue(assembly, out path)) return path;
            return assembly.Location;
        }

        internal static string Identity(Assembly assembly)
        {
            return Identity(SourcePath(assembly));
        }

        internal static string Identity(PluginInfo plugin)
        {
            return plugin.Instance ? Identity(plugin.Instance.GetType().Assembly) : Identity(plugin.Location);
        }

        // The resolver may see a second copy before BepInEx selects the active
        // plugin. An XML override is valid only for the instance actually in use.
        static bool ActiveXmlReader()
        {
            var owner = AppDomain.CurrentDomain.GetData(Prefix + "XmlOwner") as Assembly;
            PluginInfo plugin;
            return owner != null && Chainloader.PluginInfos.TryGetValue("com.sinai.SideLoader", out plugin)
                && plugin.Instance && ReferenceEquals(plugin.Instance.GetType().Assembly, owner);
        }

        internal static string Identity(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            path = Path.GetFullPath(path);
            bool xml = path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);
            if (xml && !ActiveXmlReader()) return DiskHash(path);
            var hashes = AppDomain.CurrentDomain.GetData(Prefix + (xml ? "XmlHashes" : "FileHashes")) as IDictionary<string, string>;
            string known;
            if (hashes != null && hashes.TryGetValue(path, out known)) return known;
            return DiskHash(path);
        }

        internal static string DiskHash(string path)
        {
            using (var input = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }

        internal static string ReadXml(string path)
        {
            if (!ActiveXmlReader()) return File.ReadAllText(path);
            var read = AppDomain.CurrentDomain.GetData(Prefix + "ReadAllBytes") as Func<string, byte[]>;
            if (read == null) return File.ReadAllText(path);
            using (var reader = new StreamReader(new MemoryStream(read(Path.GetFullPath(path)), false)))
                return reader.ReadToEnd();
        }
    }

    // With Fast Load 1.0.2, five of the eight former defaults already match.
    // Intercept only its three remaining switches, never its saved settings.
    // All of the settings and the hash below belong to this Fixes plugin.
    internal static class FastLoadSession
    {
        internal const string PluginId = "tchernobill.fastload";
        const string Supported = "dad2e815c745613ab12917c8156a9ccbb1e64d5e2b1e1c3ec8a917090f9edf46";
        static bool active;
        static ConfigEntry<string> marker;

        internal static void Install(ConfigFile config, ManualLogSource log)
        {
            try
            {
                PluginInfo loaded;
                if (!Chainloader.PluginInfos.TryGetValue(PluginId, out loaded) || !loaded.Instance) return;
                if (!File.Exists(Path.Combine(Paths.PluginPath, "Outwardz-Aetherial_Endeavors", "manifest.json"))) return;
                if (RuntimeFiles.Identity(loaded) != Supported) return;
                var atLaunch = AppDomain.CurrentDomain.GetData("Outwardz.AEF.61.FreshFastLoad");
                if (!(atLaunch is bool)) return;
                var path = loaded.Instance.Config.ConfigFilePath;
                if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return;
                if (!Eligible(config, path, (bool)atLaunch)) return;

                var type = loaded.Instance.GetType();
                var check = AccessTools.DeclaredMethod(type, "On", new[] { typeof(ConfigEntry<bool>), typeof(string) });
                var switches = AccessTools.DeclaredField(type, "s_cli");
                if (check == null || !check.IsStatic || check.ReturnType != typeof(bool) || switches == null || !switches.IsStatic)
                    throw new MissingMemberException("Fast Load 1.0.2 switch API");
                if (switches.GetValue(null) != null) return; // Respect --fastload command line choices.

                new Harmony("Outwardz.AetherialEndeavorsFixes.FastLoadSession").Patch(check,
                    postfix: new HarmonyMethod(typeof(FastLoadSession), "CheckSwitch"));
                active = true;
                loaded.Instance.Config.SettingChanged += Changed;
                log.LogInfo("Fast Load pack defaults applied in memory. Editing Fast Load settings disables the override.");
            }
            catch (Exception ex)
            {
                active = false;
                log.LogWarning("Fast Load defaults unavailable. Retaining the plugin's own behavior. " + ex.Message);
            }
        }

        internal static bool Eligible(ConfigFile config, string path, bool fresh)
        {
            // A matching marker lets the same profile retain pack defaults
            // after restart. Existing player configs never get enrolled.
            marker = config.Bind("Startup", "Initial Fast Load file", "",
                "Fingerprint of the fresh Fast Load configuration. Clearing it restores Fast Load's normal behavior after restart.");
            if (!fresh && string.IsNullOrEmpty(marker.Value)) return false;
            string current = RuntimeFiles.DiskHash(path);
            if (!fresh && current != marker.Value) { marker.Value = ""; return false; }
            if (fresh)
            {
                marker.Value = "";
                // Honor the old opt-out without modifying or creating its file.
                var legacy = Path.Combine(Path.GetDirectoryName(path), "Outwardz.AetherialEndeavorsFixes.Preloader.cfg");
                if (File.Exists(legacy))
                {
                    if ((File.GetAttributes(legacy) & FileAttributes.ReparsePoint) != 0) return false;
                    var prior = new ConfigFile(legacy, false) { SaveOnConfigSet = false };
                    if (!prior.Bind("Compatibility", "Repair supported files", true).Value ||
                        !prior.Bind("Compatibility", "Initialize Fast Load", true).Value) return false;
                }
                marker.Value = current;
            }
            return config.Bind("Startup", "Use safer Fast Load defaults", true,
                "For a new pack profile, keep both memory cleanups and normal SideLoader texture and bundle loading. Never changes Fast Load settings. Restart to apply.").Value;
        }

        static void Changed(object sender, SettingChangedEventArgs args)
        {
            active = false;
            marker.Value = "";
        }

        static void CheckSwitch(string __1, ref bool __result)
        {
            if (active && (__1 == "gc" || __1 == "sltex" || __1 == "slbundle")) __result = false;
        }
    }
}
