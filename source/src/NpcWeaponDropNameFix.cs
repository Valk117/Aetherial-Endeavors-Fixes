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
    internal static class NpcWeaponDropNameFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.NpcWeaponDropNames";
        static FieldInfo nameKey;
        static FieldInfo itemCache;
        static string Hash(string path)
        {
            using (var input = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }
        internal static void Install(string managed, ManualLogSource logger)
        {
            var harmony = new Harmony(Owner);
            harmony.UnpatchSelf();
            try
            {
                var assembly = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "JohBenjiNPCWeapons");
                if (assembly == null) return;
                string hash = Hash(assembly.Location);
                if ((hash != "964c953253bf2e1e59f9d2008fcdd6c0ef4ba1dbbdf5bc534e579af2064b1550" &&
                     hash != "4190af76a11be867e8e9a1ffd184b936b87ed18fc134452ea33fc60cccac5193") ||
                    !DonorSceneFixes.SupportedGame(managed))
                    throw new InvalidOperationException("NPC Weapons or game build differs from the verified build.");
                nameKey = AccessTools.Field(typeof(Character), "m_nameLocKey");
                itemCache = AccessTools.Field(typeof(ItemStats), "m_item");
                if (nameKey == null || nameKey.FieldType != typeof(string))
                    throw new InvalidOperationException("Native character localization key is unavailable.");
                if (itemCache == null || itemCache.FieldType != typeof(Item))
                    throw new InvalidOperationException("Native item cache is unavailable.");
                var type = assembly.GetType("JohBenjiNPCWeapons.DTAppend", true);
                var methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Public).Where(m => m.Name == "Apply").ToArray();
                if (methods.Length != 1 || methods[0].ReturnType != typeof(void) || methods[0].GetParameters().Length != 1)
                    throw new InvalidOperationException("Unexpected NPC Weapons drop matcher signature.");
                harmony.Patch(methods[0], transpiler: new HarmonyMethod(typeof(NpcWeaponDropNameFix), "Transpile"));
                logger.LogInfo("NPC Weapons localized Guardian drops ready: stable boss identity used for internal drop matching.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("NPC Weapons localized Guardian drops inactive; original behavior retained. " + ex);
            }
        }
        static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var getter = AccessTools.PropertyGetter(typeof(Character), "Name");
            var replacement = AccessTools.Method(typeof(NpcWeaponDropNameFix), "DropMatchName");
            var statsItem = AccessTools.Field(typeof(ItemStats), "m_item");
            var itemFallback = AccessTools.Method(typeof(NpcWeaponDropNameFix), "DropCheckItem");
            if (code.Count(c => c.Calls(getter)) != 2)
                throw new InvalidOperationException("Expected exactly two display-name reads in the verified NPC Weapons drop matcher.");
            if (code.Count(c => c.opcode == OpCodes.Ldfld && Equals(c.operand, statsItem)) != 1)
                throw new InvalidOperationException("Expected one cached item read in the verified NPC Weapons duplicate check.");
            foreach (var instruction in code)
            {
                if (instruction.Calls(getter))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = replacement;
                }
                else if (instruction.opcode == OpCodes.Ldfld && Equals(instruction.operand, statsItem))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = itemFallback;
                }
            }
            return code;
        }
        // Canonicalize only this optional mod's internal table lookup. Native UI
        // names, authored loot tables, generation, and duplicate checks stay native.
        static string DropMatchName(Character character)
        {
            if (character && character.OwnerPlayerSys == null &&
                (string)nameKey.GetValue(character) == "Golem_Basic2")
                return "Guardian of the Compass";
            return character.Name;
        }
        // The author's scan can encounter the same actor twice in one callback.
        // An inactive pouch's newly instantiated item has not run Awake yet,
        // so its ItemStats cache is empty even though its Item component exists.
        static Item DropCheckItem(ItemStats stats)
        {
            var cached = (Item)itemCache.GetValue(stats);
            return cached ? cached : stats.GetComponent<Item>();
        }
    }
}
