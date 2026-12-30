using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class CrusaderTrainerFactionFix
    {
        static Type faction;

        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            LocalCoopOwnership.InstallPlugin("com.ehaugw.crusaderclass",
                "dc4f1dedbc77f5dbb6a72c855e5af5510e2c68516d2d58c1cebaece9c20243cb",
                (assembly, harmony) =>
                {
                    faction = assembly.GetType("Crusader.FactionSelector+CrusaderFaction", true);
                    if (!faction.IsEnum) throw new InvalidOperationException("Crusader faction type changed.");
                    var setup = AccessTools.DeclaredMethod(assembly.GetType("Crusader.KlausNPC", true), "SetupClientSide");
                    harmony.Patch(setup, transpiler: new HarmonyMethod(typeof(CrusaderTrainerFactionFix), "ReplaceLookup"));
                    log.LogInfo("Klaus's trainer now resolves an unsynchronized local faction from the character's quest knowledge.");
                }, log, "TrainerFaction");
        }

        static IEnumerable<CodeInstruction> ReplaceLookup(IEnumerable<CodeInstruction> code)
        {
            var dictionary = typeof(Dictionary<,>).MakeGenericType(typeof(string), faction);
            var getter = AccessTools.PropertyGetter(dictionary, "Item");
            var resolve = AccessTools.DeclaredMethod(typeof(CrusaderTrainerFactionFix), "ResolveFaction")
                .MakeGenericMethod(faction);
            int count = 0;
            foreach (var instruction in code)
            {
                if (instruction.Calls(getter))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = resolve;
                    count++;
                }
                yield return instruction;
            }
            if (count != 1) throw new InvalidOperationException("Klaus's faction lookup changed.");
        }

        static T ResolveFaction<T>(Dictionary<string, T> factions, string uid) where T : struct
        {
            T value;
            if (uid != null && factions != null && factions.TryGetValue(uid, out value)) return value;
            // The original uses the same faction quest IDs, with Blue Chamber taking precedence.
            var split = SplitScreenManager.Instance;
            if (split && uid != null)
                foreach (var local in split.LocalPlayers)
                {
                    var character = local.AssignedCharacter;
                    if (!character || character.UID.Value != uid || !character.Inventory ||
                        !character.Inventory.QuestKnowledge) continue;
                    var quests = character.Inventory.QuestKnowledge;
                    if (quests.IsItemLearned(7011201)) return Factions<T>.BlueChamber;
                    if (quests.IsItemLearned(7011304)) return Factions<T>.HeroicKingdom;
                    if (quests.IsItemLearned(7011101)) return Factions<T>.HolyMission;
                    break;
                }
            return Factions<T>.None;
        }

        static class Factions<T> where T : struct
        {
            internal static readonly T BlueChamber = Parse("BlueChamber");
            internal static readonly T HeroicKingdom = Parse("HeroicKingdom");
            internal static readonly T HolyMission = Parse("HolyMission");
            internal static readonly T None = Parse("None");

            static T Parse(string name) { return (T)Enum.Parse(typeof(T), name); }
        }
    }
}
