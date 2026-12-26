using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class OrstenStockFix
    {
        const string OldTable = "EngineerOrnsten-custom";
        static FieldInfo identifier, selectors, additions, registeredTables;

        internal static void Install(ManualLogSource log)
        {
            var sideLoader = AccessTools.TypeByName("SideLoader.SL");
            if (sideLoader == null) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.OrstenStock");
            try
            {
                var assembly = sideLoader.Assembly;
                var addition = assembly.GetType("SideLoader.SL_DropTableAddition", true);
                identifier = AccessTools.DeclaredField(assembly.GetType("SideLoader.SL_ItemSource", true), "IdentifierName");
                selectors = AccessTools.DeclaredField(addition, "SelectorTargets");
                additions = AccessTools.DeclaredField(addition, "DropTableUIDsToAdd");
                registeredTables = AccessTools.DeclaredField(assembly.GetType("SideLoader.SL_DropTable", true), "s_registeredTables");
                var generate = AccessTools.DeclaredMethod(addition, "GenerateItems", new[] { typeof(Transform) });
                if (identifier == null || selectors == null || additions == null || registeredTables == null || generate == null)
                    throw new MissingMemberException("Unexpected SideLoader drop table layout.");

                harmony.Patch(generate, prefix: new HarmonyMethod(typeof(OrstenStockFix), "HasStockTable"));
                log.LogInfo("Engineer Orsten obsolete NPC Weapons stock link repair ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Engineer Orsten stock link repair could not start. " + error);
            }
        }

        static bool HasStockTable(object __instance)
        {
            if ((string)identifier.GetValue(__instance) != "ItemSource-EngineerOrsten") return true;
            var targets = selectors.GetValue(__instance) as List<string>;
            var tables = additions.GetValue(__instance) as List<string>;
            var registry = registeredTables.GetValue(null) as IDictionary;
            return targets == null || targets.Count != 2 ||
                !targets.Contains("8OdZ4OF9JUOaQOIAG4fZGw") || !targets.Contains("J8OmsJUfxEys5t5wxYSXeA") ||
                tables == null || tables.Count != 1 || tables[0] != OldTable || registry == null || registry.Contains(OldTable);
        }
    }
}
