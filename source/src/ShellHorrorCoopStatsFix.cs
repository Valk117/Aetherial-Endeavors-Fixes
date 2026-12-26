using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class ShellHorrorCoopStatsFix
    {
        static readonly ConditionalWeakTable<CharacterStats, object> Deferred = new ConditionalWeakTable<CharacterStats, object>();
        static MethodInfo apply;
        static FieldInfo delayed;
        static ManualLogSource log;

        internal static void Install(string managed, ManualLogSource logger)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            log = logger;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.ShellHorrorCoopStats");
            try
            {
                apply = AccessTools.DeclaredMethod(typeof(CharacterStats), "ApplyCoopStats", Type.EmptyTypes);
                delayed = AccessTools.DeclaredField(typeof(CharacterStats), "m_delayedApplyCoopStats");
                if (apply == null || delayed == null || delayed.FieldType != typeof(bool))
                    throw new InvalidOperationException("The native co-op stats retry layout changed.");
                var hook = new HarmonyMethod(typeof(ShellHorrorCoopStatsFix), "GuardApplyCall");
                harmony.Patch(AccessTools.DeclaredMethod(typeof(CharacterStats), "OnEnable", Type.EmptyTypes), transpiler: hook);
                harmony.Patch(AccessTools.DeclaredMethod(typeof(CharacterStats), "Update", Type.EmptyTypes), transpiler: hook);
                logger.LogInfo("Shell Horror co-op stats initialization repair ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Shell Horror co-op stats initialization repair could not start. " + error);
            }
        }

        static IEnumerable<CodeInstruction> GuardApplyCall(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = instructions.ToList();
            var call = code.Single(instruction => instruction.Calls(apply));
            int index = code.IndexOf(call);
            if (index == 0 || code[index - 1].opcode != OpCodes.Ldarg_0 || index + 1 >= code.Count ||
                code[index + 1].opcode != OpCodes.Ret || call.blocks.Count != 0)
                throw new InvalidOperationException("The native co-op stats call has moved.");

            // HarmonyX still runs other prefixes when the original is skipped. Guard the two native call sites
            // so Raid Mode's prefix never receives a partially initialized creature.
            var run = generator.DefineLabel();
            var done = generator.DefineLabel();
            var start = new CodeInstruction(OpCodes.Dup);
            start.labels.AddRange(call.labels);
            call.labels.Clear();
            call.labels.Add(run);
            code[index + 1].labels.Add(done);
            code.InsertRange(index, new[] {
                start,
                new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(ShellHorrorCoopStatsFix), "ShouldApply")),
                new CodeInstruction(OpCodes.Brtrue_S, run),
                new CodeInstruction(OpCodes.Pop),
                new CodeInstruction(OpCodes.Br_S, done)
            });
            return code;
        }

        static bool ShouldApply(CharacterStats stats)
        {
            // The clone can still belong to Champions' persistent holding scene on its first OnEnable.
            var name = stats.name;
            if (name != "ElattLurker_ShellHorror_NIxgJCDhDE2HlcU1YhW0Ww" &&
                !name.StartsWith("ElattAmbush_", StringComparison.Ordinal)) return true;

            var character = stats.GetComponent<Character>();
            var inventory = character ? character.Inventory : null;
            if (character && character.IsStartInitDone && inventory && inventory.Equipment && inventory.Equipment.EquipmentSlots != null && inventory.SkillKnowledge)
            {
                if (Deferred.Remove(stats)) log.LogDebug(name + " resumed the native co-op stat calculation after initialization.");
                return true;
            }

            // CharacterStats.Update already consumes this flag and retries ApplyCoopStats.
            object previous;
            if (!Deferred.TryGetValue(stats, out previous))
            {
                Deferred.Add(stats, new object());
                log.LogDebug(name + " deferred co-op stat calculation until its equipment and skill knowledge initialize.");
            }
            delayed.SetValue(stats, true);
            return false;
        }
    }
}
