using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using Mono.Cecil;

namespace ValCoopCompatibility
{
    // BepInEx calls Initialize before Chainloader discovers/loads gameplay plugins.
    // No game or target-mod types are referenced by this assembly.
    public static class Preloader
    {
        static readonly ManualLogSource Log = Logger.CreateLogSource("Aetherial Endeavors Fixes");
        public static IEnumerable<string> TargetDLLs { get { return new string[0]; } }
        public static void Patch(AssemblyDefinition assembly) { }
        public static void Initialize()
        {
            Log.LogInfo("Aetherial Endeavors Fixes 0.1.58: checking supported files before mod loading.");
            try
            {
                FastLoadPreset.Apply(Paths.PluginPath, Paths.ConfigPath, message => Log.LogInfo(message), message => Log.LogWarning(message));
            }
            catch (Exception error) { Log.LogWarning("Fast Load preset could not be checked. " + error); }
            try
            {
                AssemblyRepairs.ReferenceDirectories = new[] { Paths.ManagedPath, Path.Combine(Paths.BepInExRootPath, "core") };
                var state = Path.Combine(Path.Combine(Paths.BepInExRootPath, "cache"), RepairEngine.StateFolder);
                try { KazitePackRepair.Run(Paths.PluginPath, state, Log); }
                catch (Exception error) { Log.LogWarning("KaziteBlademaster repair could not complete. " + error); }
                try { LokisBackpackPackRepair.Run(Paths.PluginPath, state, Log); }
                catch (Exception error) { Log.LogWarning("Loki's Backpack Enchantments repair could not complete. " + error); }
                RepairEngine.Run(Paths.PluginPath, state, false, message =>
                {
                    if (message.StartsWith("FAILED")) Log.LogError(message);
                    else if (message.StartsWith("SKIPPED")) Log.LogWarning(message);
                    else Log.LogInfo(message);
                });
            }
            catch (Exception error) { Log.LogError("Repair scan failed; see README for recovery. " + error); }
        }
    }
}
