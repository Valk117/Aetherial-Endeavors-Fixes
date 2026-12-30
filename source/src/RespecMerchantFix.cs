using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class RespecMerchantFix
    {
        const string AssemblyName = "ModifAmorphic.Outward.RespecPotions";
        const string Fingerprint = "0c63b290b0cb62debc686a1daaba15e940367b4045af18aeeda1159ed7feb109";

        internal static void Install(ManualLogSource log)
        {
            try
            {
                var module = RoutineModDiagnostics.FindType(AssemblyName,
                    "ModifAmorphic.Outward.Modules.Merchants.MerchantModule", Fingerprint);
                if (module == null || !DonorSceneFixes.SupportedGame(BepInEx.Paths.ManagedPath)) return;
                var append = AccessTools.DeclaredMethod(module, "AppendCustomDrops");
                var h = new Harmony("Outwardz.AetherialEndeavorsFixes.RespecMerchant");
                h.Patch(append, transpiler: new HarmonyMethod(typeof(RespecMerchantFix), "ResolveShopArea"));
                log.LogInfo("RespecPotions 1.0.3 merchant scene fallback ready.");
            }
            catch (Exception e)
            {
                log.LogWarning("RespecPotions merchant scene fallback inactive: " + e.Message);
            }
        }

        // During additive preloads the active scene can be the menu. The merchant
        // already belongs to its own scene, even before Scene.isLoaded becomes true.
        // Keep the mod's area key and path filters, drop counts and refresh logic.
        static string ShopArea(AreaManager manager, Merchant merchant)
        {
            var area = manager ? manager.CurrentArea : null;
            if (area != null && !string.IsNullOrEmpty(area.SceneName)) return area.SceneName;
            if (!merchant) return string.Empty;
            var scene = merchant.gameObject.scene;
            return scene.IsValid() ? scene.name ?? string.Empty : string.Empty;
        }

        static IEnumerable<CodeInstruction> ResolveShopArea(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var current = AccessTools.PropertyGetter(typeof(AreaManager), "CurrentArea");
            var scene = AccessTools.Field(typeof(Area), "SceneName");
            // The argument is ValueTuple<Merchant, Transform, Dropable>. Reuse the
            // exact Item1 field token from the original shop path lookup.
            int i = code.FindIndex(x => x.Calls(current));
            var first = code.Select(x => x.operand).OfType<FieldInfo>().FirstOrDefault(
                f => f.Name == "Item1" && f.FieldType == typeof(Merchant));
            if (i < 1 || i+1 >= code.Count || first == null ||
                !code[i+1].LoadsField(scene) || code[i+1].labels.Count != 0 ||
                code[i].blocks.Count != 0 || code[i+1].blocks.Count != 0 ||
                code.Count(x => x.Calls(current)) != 1)
                throw new InvalidOperationException("Unexpected merchant area lookup.");
            // AreaManager.Instance is already on the stack.
            var arg = new CodeInstruction(OpCodes.Ldarg_1);
            arg.labels.AddRange(code[i].labels);
            code[i] = arg;
            code[i+1] = new CodeInstruction(OpCodes.Ldfld, first);
            code.Insert(i+2, new CodeInstruction(OpCodes.Call,
                AccessTools.Method(typeof(RespecMerchantFix), "ShopArea")));
            return code;
        }
    }
}
