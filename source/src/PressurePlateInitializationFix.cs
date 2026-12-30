using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class PressurePlateInitializationFix
    {
        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.PressurePlateInitialization");
            try
            {
                var firstUpdate = AccessTools.DeclaredMethod(typeof(DeployableTrap), "ProcessFirstUpdate", Type.EmptyTypes);
                if (firstUpdate == null) throw new MissingMethodException(typeof(DeployableTrap).FullName, "ProcessFirstUpdate");
                harmony.Patch(firstUpdate, transpiler: new HarmonyMethod(typeof(PressurePlateInitializationFix), "GuardDetector"));
                log.LogInfo("Pressure plate first-update repair ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Pressure plate first-update repair could not start. " + error);
            }
        }

        static IEnumerable<CodeInstruction> GuardDetector(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var detector = AccessTools.DeclaredField(typeof(DeployableTrap), "m_detectCollider");
            var setter = AccessTools.PropertySetter(typeof(Collider), "enabled");
            var enable = code.Select((instruction, index) => index).Single(index => index >= 2 &&
                code[index].Calls(setter) && code[index - 1].opcode == OpCodes.Ldc_I4_1 && code[index - 2].LoadsField(detector));
            code[enable].opcode = OpCodes.Call;
            code[enable].operand = AccessTools.DeclaredMethod(typeof(PressurePlateInitializationFix), "EnableIfPresent");
            return code;
        }

        // Ordinary pressure plates have a TrapTrigger. The separate detection collider belongs to runic traps.
        static void EnableIfPresent(Collider detector, bool enabled)
        {
            if (detector) detector.enabled = enabled;
        }
    }
}
