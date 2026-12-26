using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class GatheringNotificationFix
    {
        static ManualLogSource log;
        static bool reported;

        internal static void Install(string managed, ManualLogSource logger)
        {
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed))
                {
                    logger.LogWarning("Gathering notification fix inactive: unsupported game build.");
                    return;
                }
                var target = typeof(GatherableInteraction).GetMethod("Activate", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, new[] { typeof(Character) }, null);
                if (target == null || target.ReturnType != typeof(void))
                    throw new InvalidOperationException("Gathering entry differs from the tested build.");
                log = logger;
                new Harmony("Outwardz.AetherialEndeavorsFixes.GatheringNotification").Patch(target,
                    transpiler: new HarmonyMethod(typeof(GatheringNotificationFix).GetMethod("Transpile", BindingFlags.Static | BindingFlags.NonPublic)));
                logger.LogInfo("Co-op gathering notification fix ready.");
            }
            catch (Exception ex)
            {
                logger.LogWarning("Gathering notification fix could not start; other fixes remain active. " + ex);
            }
        }

        static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var notification = typeof(CharacterUI).GetMethod("ShowInfoNotification", new[] { typeof(string) });
            var matches = code.Where(i => i.opcode == OpCodes.Callvirt && Equals(i.operand, notification)).ToArray();
            if (notification == null || notification.ReturnType != typeof(void) || matches.Length != 1)
                throw new InvalidOperationException("Gathering notification call differs from the tested build.");
            // Replace only the UI call, retaining its arguments, labels and exception blocks.
            // Tool checks, normal activation, networking and notification cooldown still run.
            matches[0].opcode = OpCodes.Call;
            matches[0].operand = typeof(GatheringNotificationFix).GetMethod("NotifyIfPresent", BindingFlags.Static | BindingFlags.NonPublic);
            return code;
        }

        static void NotifyIfPresent(CharacterUI ui, string message)
        {
            if (ui)
            {
                ui.ShowInfoNotification(message);
                return;
            }
            // A remote character has no local UI on the host. Do not send its
            // notification to the host or bypass the original required-item check.
            if (!reported && log != null)
            {
                reported = true;
                log.LogInfo("Skipped a gathering notification without a local character UI; required-item checks were preserved.");
            }
        }
    }
}
