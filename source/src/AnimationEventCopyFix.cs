using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class AnimationEventCopyFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.AnimationEventCopy";
        static ConditionalWeakTable<AnimationClip, object> targets = new ConditionalWeakTable<AnimationClip, object>();
        static readonly HashSet<string> clips = new HashSet<string>(new[] {
            "pistolshot", "handgunshot", "musketshot", "musketshotfix", "dualshot", "reloadpistol", "reloadhandgun"
        }, StringComparer.Ordinal);
        static ManualLogSource log;
        static bool warned;

        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        static IEnumerable<string> PackDirectories(string root)
        {
            if (!Directory.Exists(root) || (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0) yield break;
            var manifest = Path.Combine(root, "manifest.txt");
            if (File.Exists(manifest) && (File.GetAttributes(manifest) & FileAttributes.ReparsePoint) == 0 &&
                File.ReadAllText(manifest).Trim() == "classfixesmas") yield return root;
            foreach (var child in Directory.GetDirectories(root))
            {
                if (child.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) || child.EndsWith(".old", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var found in PackDirectories(child)) yield return found;
            }
        }
        static bool SupportedFiles(string directory)
        {
            foreach (var entry in AnimationEventKnown.Files)
            {
                var file = Path.Combine(directory, entry.Key.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(file) || (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0 || Hash(file) != entry.Value) return false;
                var parent = Path.GetDirectoryName(file);
                while (parent.Length >= directory.Length)
                {
                    if ((File.GetAttributes(parent) & FileAttributes.ReparsePoint) != 0) return false;
                    if (parent == directory) break;
                    parent = Path.GetDirectoryName(parent);
                }
            }
            return true;
        }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            var harmony = new Harmony(Owner);
            harmony.UnpatchSelf();
            log = logger;
            try
            {
                var packs = PackDirectories(plugins).ToArray();
                if (packs.Length == 0) return;
                if (packs.Length != 1 || !SupportedFiles(packs[0]) || !DonorSceneFixes.SupportedGame(managed))
                    throw new InvalidOperationException("Classfixes gun definitions, animation assets or game differ from the verified build.");
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null || Hash(side.Location) != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052")
                    throw new InvalidOperationException("Unsupported SideLoader build.");
                var type = side.GetType("SideLoader.CustomAnimations", true);
                var getClip = AccessTools.Method(type, "GetClipFromSLPack", new[] { typeof(string), typeof(string), typeof(string) });
                var copy = AccessTools.Method(type, "CopyAnimationEvents", new[] { typeof(AnimationClip), typeof(AnimationClip) });
                if (getClip == null || getClip.ReturnType != typeof(AnimationClip) || copy == null || copy.ReturnType != typeof(void))
                    throw new InvalidOperationException("Unsupported animation-copy API.");
                harmony.Patch(getClip, postfix: new HarmonyMethod(typeof(AnimationEventCopyFix), "RegisterClip"));
                harmony.Patch(copy, prefix: new HarmonyMethod(typeof(AnimationEventCopyFix), "BeforeCopy"),
                    postfix: new HarmonyMethod(typeof(AnimationEventCopyFix), "AfterCopy"));
                logger.LogInfo("Classfixes gun animation fix ready: repeated shared-clip event copies no longer multiply casts.");
                WindBulletFix.Install(logger);
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                targets = new ConditionalWeakTable<AnimationClip, object>();
                logger.LogWarning("Gun animation compatibility inactive; original event copying retained. " + ex);
            }
        }
        static void RegisterClip(string __0, string __1, string __2, AnimationClip __result)
        {
            if (__0 == "classfixesmas" && __1 == __2 && clips.Contains(__1) && __result)
                targets.GetValue(__result, ignored => new object());
        }
        static void BeforeCopy(AnimationClip __1, out AnimationEvent[] __state)
        {
            __state = null;
            object marker;
            if (__1 && targets.TryGetValue(__1, out marker)) __state = __1.events;
        }
        static bool Same(AnimationEvent a, AnimationEvent b)
        {
            return a != null && b != null && a.time.Equals(b.time) && a.functionName == b.functionName &&
                a.intParameter == b.intParameter && a.floatParameter.Equals(b.floatParameter) &&
                a.stringParameter == b.stringParameter && a.objectReferenceParameter == b.objectReferenceParameter &&
                a.messageOptions == b.messageOptions;
        }
        // Preserve the original clip and intentional repeated source events.
        // Only copies already represented on the target are redundant. For
        // each exact time/payload, retain max(existing count, copied count).
        internal static AnimationEvent[] MergeCopies(AnimationEvent[] before, AnimationEvent[] after)
        {
            if (before == null || after == null || after.Length < before.Length) return after;
            if (before.Any(e => e == null) || after.Any(e => e == null)) return after;
            foreach (var prior in before)
            {
                if (after.Count(e => Same(e, prior)) < before.Count(e => Same(e, prior))) return after;
            }
            // Unity sorts events by time when AddEvent inserts them, so the
            // original events need not remain a prefix of the returned array.
            var kept = new List<AnimationEvent>();
            for (int n = 0; n < after.Length; n++)
            {
                int existing = before.Count(e => Same(e, after[n]));
                int total = after.Count(e => Same(e, after[n]));
                int wanted = Math.Max(existing, total - existing);
                if (kept.Count(e => Same(e, after[n])) < wanted) kept.Add(after[n]);
            }
            return kept.Count == after.Length ? after : kept.ToArray();
        }
        static void AfterCopy(AnimationClip __1, AnimationEvent[] __state)
        {
            if (__state == null || !__1) return;
            try
            {
                var after = __1.events;
                var merged = MergeCopies(__state, after);
                if (merged.Length != after.Length) __1.events = merged;
            }
            catch (Exception ex)
            {
                if (!warned && log != null) { warned = true; log.LogWarning("Animation event copy retained after validation failure: " + ex); }
            }
        }
    }
}
