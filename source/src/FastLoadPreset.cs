using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ValCoopCompatibility
{
    internal static class FastLoadPreset
    {
        const string PackDirectory = "Outwardz-Aetherial_Endeavors";
        const string FastLoadDirectory = "Tchernobill-Fast_Load";
        const string FastLoadGuid = "tchernobill.fastload";

        static readonly Dictionary<ConfigDefinition, string> Values = new Dictionary<ConfigDefinition, string>
        {
            { new ConfigDefinition("Loading", "Remove fixed waits"), "true" },
            { new ConfigDefinition("Loading", "Fixed wait scale"), "0" },
            { new ConfigDefinition("Loading", "High loading priority"), "true" },
            { new ConfigDefinition("Loading", "Skip low-memory transition scene"), "false" },
            { new ConfigDefinition("Loading", "Skip second memory cleanup"), "false" },
            { new ConfigDefinition("SideLoader start-up", "Decode textures in background"), "false" },
            { new ConfigDefinition("SideLoader start-up", "Open asset bundles asynchronously"), "false" },
            { new ConfigDefinition("SideLoader start-up", "Verify decoded textures"), "false" },
        };

        internal static void Apply(string plugins, string configDirectory, Action<string> info, Action<string> warn)
        {
            if (!File.Exists(Path.Combine(plugins, PackDirectory, "manifest.json")))
                return;

            string directory = Path.Combine(plugins, FastLoadDirectory);
            if (!Directory.Exists(directory))
                return;

            var libraries = Directory.GetFiles(directory, "*.dll", SearchOption.AllDirectories);
            if (libraries.Length == 0)
                return;

            string path = Path.Combine(configDirectory, FastLoadGuid + ".cfg");
            var config = new ConfigFile(path, false) { SaveOnConfigSet = false };
            int changes = 0;
            foreach (var setting in Values)
            {
                var entry = config.Bind(setting.Key, string.Empty, (ConfigDescription)null);
                if (entry.Value == setting.Value)
                    continue;

                entry.Value = setting.Value;
                changes++;
            }
            if (changes > 0)
            {
                config.Save();
                info("Restored " + changes + " Aetherial Endeavors Fast Load setting(s) before plugin startup.");
            }

            CheckSchema(libraries, warn);
        }

        static void CheckSchema(IEnumerable<string> libraries, Action<string> warn)
        {
            foreach (string library in libraries)
            {
                using (var module = ModuleDefinition.ReadModule(library))
                {
                    foreach (var type in module.Types)
                    {
                        var metadata = type.CustomAttributes.FirstOrDefault(attribute =>
                            attribute.AttributeType.FullName == "BepInEx.BepInPlugin" &&
                            attribute.ConstructorArguments.Count == 3 &&
                            (string)attribute.ConstructorArguments[0].Value == FastLoadGuid);
                        if (metadata == null)
                            continue;

                        var literals = new HashSet<string>(type.Methods.Where(method => method.HasBody)
                            .SelectMany(method => method.Body.Instructions)
                            .Where(instruction => instruction.OpCode == OpCodes.Ldstr)
                            .Select(instruction => (string)instruction.Operand), StringComparer.Ordinal);
                        var missing = Values.Keys.Where(key => !literals.Contains(key.Section) || !literals.Contains(key.Key))
                            .Select(key => key.Section + " / " + key.Key).ToArray();
                        if (missing.Length > 0)
                            warn("Fast Load " + metadata.ConstructorArguments[2].Value +
                                " configuration needs review. Preset bindings could not be verified for " + string.Join(", ", missing) + ".");
                        return;
                    }
                }
            }
            warn("Fast Load configuration needs review. The expected plugin GUID was not found in the installed package.");
        }
    }
}
