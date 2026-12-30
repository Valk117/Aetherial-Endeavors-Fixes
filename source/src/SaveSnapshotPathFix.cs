using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class SaveSnapshotPathFix
    {
        const string TimestampFormat = "yyyyMMddHHmmss";
        static FieldInfo current;

        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.SaveSnapshotPath");
            try
            {
                current = AccessTools.DeclaredField(typeof(CharacterSaveInstanceHolder), "m_currentSaveInstance");
                if (current == null || current.FieldType != typeof(SaveInstance))
                    throw new MissingFieldException("CharacterSaveInstanceHolder", "m_currentSaveInstance");
                var prepare = AccessTools.DeclaredMethod(typeof(CharacterSaveInstanceHolder), "PrepareInstance",
                    new[] { typeof(bool), typeof(bool) });
                if (prepare == null) throw new MissingMethodException("CharacterSaveInstanceHolder", "PrepareInstance");
                harmony.Patch(prepare, transpiler: new HarmonyMethod(typeof(SaveSnapshotPathFix), "UseUniqueTimestamp"));
                log.LogInfo("Rapid-save snapshot path repair ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Rapid-save snapshot path repair could not start. " + error);
            }
        }

        static IEnumerable<CodeInstruction> UseUniqueTimestamp(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var format = AccessTools.DeclaredMethod(typeof(DateTime), "ToString", new[] { typeof(string) });
            var path = AccessTools.DeclaredField(typeof(SaveInstance), "InstancePath");
            int site = code.Select((instruction, index) => index).Single(index => index > 0 && index + 1 < code.Count &&
                code[index].Calls(format) && Equals(code[index - 1].operand, TimestampFormat) &&
                code[index + 1].opcode == OpCodes.Stfld && Equals(code[index + 1].operand, path));
            if (code[site].labels.Count != 0 || code[site].blocks.Count != 0)
                throw new InvalidOperationException("Unexpected save timestamp assignment layout.");
            code[site].opcode = OpCodes.Call;
            code[site].operand = AccessTools.DeclaredMethod(typeof(SaveSnapshotPathFix), "NextTimestamp");
            code.Insert(site, new CodeInstruction(OpCodes.Ldarg_0));
            return code;
        }

        static string NextTimestamp(ref DateTime now, string format, CharacterSaveInstanceHolder holder)
        {
            var previous = (SaveInstance)current.GetValue(holder);
            if (previous == null || string.IsNullOrEmpty(previous.SaveID) || DemoManager.DemoIsActive)
                return now.ToString(format);

            // Rapid saves share the native one-second timestamp. Keep the
            // directory format and ordering so native copy and rotation work.
            var timestamp = now;
            DateTime last;
            if (DateTime.TryParseExact(previous.InstancePath, format, CultureInfo.CurrentCulture,
                DateTimeStyles.None, out last) && last >= now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond)))
                timestamp = last.AddSeconds(1);

            var root = Path.Combine(SaveManager.GetSavePath(), "Save_" + previous.SaveID);
            var name = timestamp.ToString(format);
            while (Directory.Exists(Path.Combine(root, name)))
            {
                timestamp = timestamp.AddSeconds(1);
                name = timestamp.ToString(format);
            }
            return name;
        }
    }
}
