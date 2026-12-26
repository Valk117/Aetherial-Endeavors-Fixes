using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class RunicChakramVisibilityFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.RunicChakramVisibility";
        const string SupportedRunicArsenal = "a922fe8c8c922598ab50c0925415d01c94b1eaf0906e5ed9598ec32ed8593be7";
        const int RunicChakram = -2525260;

        internal static void Install(string managed, ManualLogSource log)
        {
            var harmony = new Harmony(Owner);
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) return;
                var assembly = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "RunicArsenal");
                if (assembly == null) return;
                string hash;
                using (var stream = File.OpenRead(assembly.Location))
                using (var sha = SHA256.Create())
                    hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                if (hash != SupportedRunicArsenal)
                {
                    log.LogWarning("Runic chakram visibility compatibility inactive: unsupported Runic Arsenal file.");
                    return;
                }
                var target = AccessTools.Method(assembly.GetType("RunicArsenal.RunicArsenalPlugin", true), "IsRunicChakramRenderer", new[] { typeof(Renderer) });
                var hide = AccessTools.Method(assembly.GetType("RunicArsenal.RunicArsenalPlugin", true), "SafeHideVisual", new[] { typeof(ItemVisual) });
                if (target == null || !target.IsStatic || target.ReturnType != typeof(bool))
                    throw new InvalidOperationException("Unexpected Runic Arsenal renderer classifier.");
                if (hide == null || !hide.IsStatic || hide.ReturnType != typeof(void))
                    throw new InvalidOperationException("Unexpected Runic Arsenal visual cleanup.");
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(RunicChakramVisibilityFix), "ProtectEquippedVisual"));
                harmony.Patch(hide, prefix: new HarmonyMethod(typeof(RunicChakramVisibilityFix), "ProtectReplacementVisual"));
                log.LogInfo("Runic chakram visibility compatibility ready: cleanup preserves the current non-runic off-hand model.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Runic chakram visibility compatibility inactive; original cleanup retained. " + ex);
            }
        }

        static bool ProtectEquippedVisual(Renderer __0, ref bool __result)
        {
            if (!__0) return true;
            var visual = __0.GetComponentInParent<ItemVisual>();
            var origin = visual ? visual.GetComponent<VisualPoolOrigin>() : null;
            bool otherItem = visual && visual.ItemID != RunicChakram &&
                (visual.ItemID != 0 || !origin || origin.SourceItemID != RunicChakram);
            if (!otherItem && !IsCurrentNonRunicVisual(__0.transform)) return true;
            // Ordinary pooled models also remain in the slot between swaps.
            // Hiding them corrupts their next use. Use item identity instead of
            // the donor model's name; actual runic ghosts keep native cleanup.
            __result = false;
            return false;
        }

        static bool ProtectReplacementVisual(ItemVisual __0)
        {
            // During OnUnequip, an old equipment object's CurrentVisual can
            // already resolve to the replacement in its former visual slot.
            return !__0 || !IsCurrentNonRunicVisual(__0.transform);
        }

        static bool IsCurrentNonRunicVisual(Transform transform)
        {
            var character = transform.GetComponentInParent<Character>();
            if (!character) return false;
            var equipped = character.LeftHandEquipment;
            if (!equipped || equipped.ItemID == RunicChakram) return false;
            var visual = equipped.CurrentVisual;
            return visual && transform.IsChildOf(visual.transform);
        }
    }
}
