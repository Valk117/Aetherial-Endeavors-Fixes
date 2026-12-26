using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using SideLoader;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class ExtraRepairs058
    {
        private static readonly FieldInfo Received = AccessTools.Field(typeof(Item), "m_receivedInfos");
        private sealed class Retry
        {
            internal readonly float Until = Time.realtimeSinceStartup + 1.25f;
        }
        private static readonly ConditionalWeakTable<Item, Retry> Waiting = new ConditionalWeakTable<Item, Retry>();

        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            Apply("ItemParent", log, h =>
            {
                if (Received == null || Received.FieldType != typeof(string[])) throw new MissingFieldException("Item.m_receivedInfos");
                h.Patch(AccessTools.PropertyGetter(typeof(ItemManager), "IsAllItemSynced"),
                    transpiler: new HarmonyMethod(typeof(ExtraRepairs058), "RetryParent"));
            });
            Apply("GearSteps", log, h => h.Patch(AccessTools.Method(typeof(FootStepPlayer), "FootStep",
                new[] { typeof(RaycastHit), typeof(float), typeof(float), typeof(bool) }),
                transpiler: new HarmonyMethod(typeof(ExtraRepairs058), "WaterAndGear")));
            Apply("BlueSand", log, h => h.Patch(AccessTools.Method(typeof(SL_Item), "ApplyTexAndMats",
                new[] { typeof(Dictionary<string, List<Texture2D>>), typeof(Dictionary<string, SL_Material>), typeof(Item) }),
                prefix: new HarmonyMethod(typeof(ExtraRepairs058), "ArmorSlots")));
        }

        private static void Apply(string name, ManualLogSource log, Action<Harmony> action)
        {
            var patch = new Harmony("Outwardz.AetherialEndeavorsFixes." + name + "058");
            try
            {
                patch.UnpatchSelf();
                action(patch);
                log.LogInfo(name + " repair ready.");
            }
            catch (Exception ex)
            {
                patch.UnpatchSelf();
                log.LogWarning(name + " repair inactive. " + ex);
            }
        }

        // Delay entry into the destructive queue, never the pending-data refresh or the ready check.
        // This is the one call that queues a first sync for destruction. Leave other timeouts alone.
        private static IEnumerable<CodeInstruction> RetryParent(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var test = AccessTools.PropertyGetter(typeof(Item), "IsSyncTakeLong");
            var gate = code.Single(c => c.Calls(test));
            gate.opcode = OpCodes.Call;
            gate.operand = AccessTools.Method(typeof(ExtraRepairs058), "Expired");
            return code;
        }

        private static bool Expired(Item item)
        {
            if (!item.IsSyncTakeLong) return false;
            if (item.IsFirstSyncDone || item.IsPendingDestroy) return true;
            var data = Received.GetValue(item) as string[];
            string parent = data != null && data.Length > 4 ? data[4] : null;
            if (string.IsNullOrEmpty(parent) || parent.Length < 2 ||
                (parent[0] != '1' && !(parent[0] == '2' && item is Equipment))) return true;
            // Concurrent waits overlap. Repeated polls, including multiple per frame, cannot extend a wait.
            var limit = Waiting.GetValue(item, key => new Retry());
            return Time.realtimeSinceStartup >= limit.Until;
        }

        private static IEnumerable<CodeInstruction> WaterAndGear(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = instructions.ToList();
            int i = code.FindIndex(c => c.opcode == OpCodes.Ldstr && (string)c.operand == "Invalid step type ");
            if (i < 3 || code[i-2].opcode != OpCodes.Ldfld || ((FieldInfo)code[i-2].operand).Name != "Sounds" ||
                (code[i-1].opcode != OpCodes.Brtrue_S && code[i-1].opcode != OpCodes.Brtrue) ||
                code[i].labels.Count != 0 || code.Last().opcode != OpCodes.Ret)
                throw new InvalidOperationException("Unexpected footstep sound check.");
            // Gear and splash have played. No floor sample was requested for the delayed landing call.
            // Preserve the warning on a real missing surface and leave normal sound selection intact.
            var done = generator.DefineLabel();
            code.Last().labels.Add(done);
            code.InsertRange(i, new[] { new CodeInstruction(OpCodes.Ldarg_S, (byte)4), new CodeInstruction(OpCodes.Brtrue, done) });
            return code;
        }

        private static void ArmorSlots(ref Dictionary<string, List<Texture2D>> __0, Dictionary<string, SL_Material> __1, Item __2)
        {
            if (!__2 || __2.ItemID != -1916 || __0 == null || __1 == null) return;
            const string key = "mat_cha_bluesandarmor";
            SL_Material mat;
            List<Texture2D> sources;
            if (!__0.TryGetValue(key, out sources) || sources == null || !__1.TryGetValue(key, out mat) ||
                mat == null || mat.ShaderName != "Custom/Main Set/Main Standard" ||
                (mat.TextureConfigs != null && mat.TextureConfigs.Any(t => t != null &&
                    string.Equals(t.TextureName, "kimage", StringComparison.OrdinalIgnoreCase)))) return;
            // kimage.png in this material directory is not a texture slot. Do not edit SideLoader's cache.
            var slots = sources.Where(t => !t || !string.Equals(t.name, "kimage", StringComparison.OrdinalIgnoreCase)).ToList();
            if (slots.Count == sources.Count) return;
            __0 = new Dictionary<string, List<Texture2D>>(__0, __0.Comparer);
            __0[key] = slots;
        }
    }
}