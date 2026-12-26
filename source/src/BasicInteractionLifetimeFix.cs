using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class BasicInteractionLifetimeFix
    {
        static ManualLogSource log;
        static bool reported;

        internal static void Install(string managed, ManualLogSource logger)
        {
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed))
                {
                    logger.LogWarning("Basic interaction lifetime fix inactive: unsupported game build.");
                    return;
                }
                var target = typeof(InteractionActivator).GetMethod("OnActivateBasicInteraction", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, new[] { typeof(Character), typeof(int) }, null);
                if (target == null || target.ReturnType != typeof(void))
                    throw new InvalidOperationException("Basic interaction entry differs from the tested build.");
                log = logger;
                new Harmony("Outwardz.AetherialEndeavorsFixes.BasicInteractionLifetime").Patch(target,
                    transpiler: new HarmonyMethod(typeof(BasicInteractionLifetimeFix).GetMethod("Transpile", BindingFlags.Static | BindingFlags.NonPublic)));
                logger.LogInfo("Co-op basic interaction lifetime fix ready.");
            }
            catch (Exception ex)
            {
                logger.LogWarning("Basic interaction lifetime fix could not start; other fixes remain active. " + ex);
            }
        }

        static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var simple = typeof(IInteraction).GetMethod("Activate", new[] { typeof(Character) });
            var toggle = typeof(IInteraction).GetMethod("Activate", new[] { typeof(Character), typeof(int) });
            var a = code.Where(i => i.opcode == OpCodes.Callvirt && Equals(i.operand, simple)).ToArray();
            var b = code.Where(i => i.opcode == OpCodes.Callvirt && Equals(i.operand, toggle)).ToArray();
            if (simple == null || toggle == null || a.Length != 1 || b.Length != 1)
                throw new InvalidOperationException("Basic interaction calls differ from the tested build.");
            a[0].opcode = OpCodes.Call;
            a[0].operand = typeof(BasicInteractionLifetimeFix).GetMethod("ActivateIfPresent", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(IInteraction), typeof(Character) }, null);
            b[0].opcode = OpCodes.Call;
            b[0].operand = typeof(BasicInteractionLifetimeFix).GetMethod("ActivateIfPresent", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(IInteraction), typeof(Character), typeof(int) }, null);
            return code;
        }

        static bool IsPresent(IInteraction interaction)
        {
            var obj = interaction as UnityEngine.Object;
            if (!ReferenceEquals(interaction, null) && (ReferenceEquals(obj, null) || obj)) return true;
            // Reject a request whose action no longer exists. Never choose a different
            // action, replay the packet or report the interaction as successful.
            if (!reported && log != null)
            {
                reported = true;
                log.LogWarning("Rejected a basic interaction request with no available action. No action was replayed; matching co-op mod profiles are still required.");
            }
            return false;
        }

        static void ActivateIfPresent(IInteraction interaction, Character character)
        {
            if (IsPresent(interaction)) interaction.Activate(character);
        }

        static void ActivateIfPresent(IInteraction interaction, Character character, int toggleState)
        {
            if (IsPresent(interaction)) interaction.Activate(character, toggleState);
        }
    }
}
