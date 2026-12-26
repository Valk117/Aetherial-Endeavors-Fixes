using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal sealed class VisualPoolOrigin : MonoBehaviour
    {
        public int SourceItemID;
    }

    internal static class TransmorphicVisualPoolFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.TransmorphicVisualPool";
        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        internal static void Install(string managed, ManualLogSource log)
        {
            var harmony = new Harmony(Owner);
            harmony.UnpatchSelf();
            try
            {
                var assembly = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "ModifAmorphic.Outward.Transmorphic");
                if (assembly == null) return;
                if (Hash(assembly.Location) != "9e90798c31b31e8481d56d6eaaa8f0f148c09e76522796442520df3164be55ef" ||
                    Hash(Path.Combine(managed, "Assembly-CSharp.dll")) != "01acb2e4bf1026868f021233bbd923f50a4d971e24582412879cca955f7adfa7")
                    throw new InvalidOperationException("Unrecognized Transmorphic or game assembly.");
                var foreign = AccessTools.Method(assembly.GetType("ModifAmorphic.Outward.Modules.Items.Patches.ItemManagerPatches", true), "PutBackVisualItemIDFix");
                var putBack = AccessTools.Method(typeof(ItemManager), "PutBackVisual", new[] { typeof(int), typeof(ItemVisual) });
                var patches = Harmony.GetPatchInfo(putBack);
                var owners = patches == null ? new string[0] : patches.Prefixes.Where(p => p.PatchMethod == foreign).Select(p => p.owner).Distinct().ToArray();
                if (owners.Length == 0) throw new InvalidOperationException("Expected Transmorphic visual-return patch is not registered.");
                foreach (string name in new[] { "InstantiateVisuals", "InstantiateSpecialVisuals" })
                {
                    var method = AccessTools.Method(typeof(ItemManager), name, new[] { typeof(Item) });
                    if (method == null || !method.IsStatic || method.ReturnType != typeof(Transform))
                        throw new InvalidOperationException("Unexpected native visual factory: " + name);
                    harmony.Patch(method, postfix: new HarmonyMethod(typeof(TransmorphicVisualPoolFix), "RememberSource"));
                }
                harmony.Patch(putBack, prefix: new HarmonyMethod(typeof(TransmorphicVisualPoolFix), "BeforeReturn") { priority = Priority.Last, after = owners });
                log.LogInfo("Transmorphic visual pool compatibility ready: retextured models retain their source item identity.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Transmorphic visual pool compatibility inactive; original recycling retained. " + ex);
            }
        }
        static void RememberSource(Item __0, Transform __result)
        {
            if (!__0 || !__result || !__result.GetComponent<ItemVisual>()) return;
            var origin = __result.GetComponent<VisualPoolOrigin>();
            if (!origin) origin = __result.gameObject.AddComponent<VisualPoolOrigin>();
            origin.SourceItemID = __0.ItemID;
        }
        static void BeforeReturn(ref int __0, ItemVisual __1)
        {
            if (!__1) return;
            var origin = __1.GetComponent<VisualPoolOrigin>();
            // The filename identifies a shared donor model, not necessarily the
            // retextured item. Capture the actual source at instantiation, before
            // SetLinkedItem overwrites ItemVisual.ItemID with the wearer's item.
            // Genuine transmog visuals therefore return to their donor's pool.
            if (origin) __0 = origin.SourceItemID;
        }
    }
}
