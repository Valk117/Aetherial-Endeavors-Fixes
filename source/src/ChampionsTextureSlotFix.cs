using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class ChampionsTextureSlotFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.ChampionsTextureSlots";
        internal static void Install(string managed, ManualLogSource logger)
        {
            var harmony = new Harmony(Owner); harmony.UnpatchSelf();
            try
            {
                var assembly = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "Outward_Champions_of_Elatt");
                if (assembly == null) return;
                string hash;
                using (var input = File.OpenRead(assembly.Location)) using (var sha = SHA256.Create())
                    hash = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
                if ((hash != ChampionsKnown.Hash105 && hash != ChampionsKnown.Hash110 && hash != ChampionsKnown.Hash110Fixed) || !DonorSceneFixes.SupportedGame(managed))
                    throw new InvalidOperationException("Unsupported Champions or native game build.");
                var type = assembly.GetType("Champions_of_Elatt.TextureHotReload", true);
                var iterator = type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)
                    .Single(t => t.Name.StartsWith("<CollectMaterials>", StringComparison.Ordinal));
                harmony.Patch(AccessTools.Method(iterator, "MoveNext"), transpiler: new HarmonyMethod(typeof(ChampionsTextureSlotFix), "Transpile"));
                logger.LogInfo("Champions texture reload slot guard ready: only existing equipment slots are queried.");
            }
            catch (Exception ex) { harmony.UnpatchSelf(); logger.LogWarning("Champions texture reload slot guard inactive; original behavior retained. " + ex); }
        }
        static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var getter = AccessTools.Method(typeof(CharacterEquipment), "GetEquippedItem", new[] { typeof(EquipmentSlot.EquipmentSlotIDs) });
            if (code.Count(c => c.Calls(getter)) != 1) throw new InvalidOperationException("Unexpected Champions material collection equipment lookup.");
            foreach (var instruction in code) if (instruction.Calls(getter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(ChampionsTextureSlotFix), "ExistingSlotItem");
            }
            return code;
        }
        static Item ExistingSlotItem(CharacterEquipment equipment, EquipmentSlot.EquipmentSlotIDs slot)
        {
            if (!equipment) return null;
            var slots = equipment.EquipmentSlots; int index = (int)slot;
            return slots != null && index >= 0 && index < slots.Length ? equipment.GetEquippedItem(slot) : null;
        }
    }
}
