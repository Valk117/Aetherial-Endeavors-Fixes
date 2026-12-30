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
            Log.LogInfo("Aetherial Endeavors Fixes " + typeof(Preloader).Assembly.GetName().Version.ToString(3) + ": checking supported files before mod loading.");
            try
            {
                if (RepairEngine.HasLinkInPath(Paths.PluginPath)) throw new IOException("Linked plugin path.");
                string path = Path.Combine(Paths.ConfigPath,"tchernobill.fastload.cfg");
                AppDomain.CurrentDomain.SetData("Outwardz.AEF.61.FreshFastLoad",
                    !File.Exists(path) && !Directory.Exists(path) && !RepairEngine.HasLinkInPath(Paths.ConfigPath));
                AssemblyRepairs.ReferenceDirectories = new[] { Paths.ManagedPath, Path.Combine(Paths.BepInExRootPath, "core") };
                SideLoaderContent.Prepare(Paths.PluginPath, Log);
                RepairEngine.Run(Paths.PluginPath, message =>
                {
                    if (message.StartsWith("FAILED")) Log.LogError(message);
                    else if (message.StartsWith("SKIPPED")) Log.LogWarning(message);
                    else Log.LogInfo(message);
                });
            }
            catch (Exception error) { Log.LogError("In-memory scan failed. " + error); }
        }

        // Preparing Chainloader.Start before Unity binds its native methods can
        // initialize UnityEngine.Application too early. Wait for the 5.4.19 ready
        // event, after Chainloader.Initialize but before Start is called.
        public static void Finish()
        {
            Logger.Listeners.Add(new ReadyListener());
        }

        sealed class ReadyListener : ILogListener
        {
            bool done;
            public void LogEvent(object sender, LogEventArgs e)
            {
                if (done || e.Level != LogLevel.Message || e.Source.SourceName != "BepInEx" ||
                    (e.Data as string) != "Chainloader ready") return;
                done = true;
                try { SessionLoader.Start(Log); }
                catch (Exception error) { Log.LogError("Session setup failed. " + error); }
            }
            public void Dispose() { done = true; }
        }
    }
}
