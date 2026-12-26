using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class ChampionsSplitAudioPoolFix
    {
        private static Func<SplitableSoundSource, bool> isSplit;
        private static FieldInfo instances;

        internal static void Install(string managed, ManualLogSource log)
        {
            const string typeName = "Champions_of_Elatt.NPCs.AudioPoolRepair";
            var type = AccessTools.TypeByName(typeName);
            if (type == null) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.ChampionsSplitAudioPool");
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) return;
                using (var stream = File.OpenRead(type.Assembly.Location))
                using (var sha = SHA256.Create())
                {
                    string hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                    if (hash != ChampionsKnown.Hash110 && hash != ChampionsKnown.Hash110Fixed) return;
                }
                var signature = new[] { typeof(GlobalAudioManager), typeof(GlobalAudioManager.Sounds) };
                var health = AccessTools.DeclaredMethod(type, "IsBroken", signature);
                var forget = AccessTools.DeclaredMethod(type, "Forget", signature);
                var departure = AccessTools.DeclaredMethod(typeof(SplitScreenManager), "RemoveLocalPlayer",
                    new[] { typeof(SplitPlayer), typeof(string) });
                if (health == null || health.ReturnType != typeof(bool) || forget == null || departure == null)
                    throw new MissingMethodException("Champions sound pool methods changed.");
                var splitField = AccessTools.DeclaredField(typeof(SplitableSoundSource), "m_split");
                instances = AccessTools.DeclaredField(typeof(GlobalAudioManager), "m_soundInstances");
                if (splitField == null || splitField.FieldType != typeof(bool) || instances == null ||
                    instances.FieldType != typeof(DictionaryExt<GlobalAudioManager.Sounds, List<SplitableSoundSource>>))
                    throw new InvalidOperationException("Outward sound pool fields changed.");
                var readSplit = new DynamicMethod("IsSplitSound", typeof(bool), new[] { typeof(SplitableSoundSource) },
                    typeof(ChampionsSplitAudioPoolFix), true);
                var il = readSplit.GetILGenerator();
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Ldfld, splitField);
                il.Emit(OpCodes.Ret);
                isSplit = (Func<SplitableSoundSource, bool>)readSplit.CreateDelegate(typeof(Func<SplitableSoundSource, bool>));
                harmony.Patch(health, transpiler: new HarmonyMethod(typeof(ChampionsSplitAudioPoolFix), "UsePlaybackSource"));
                harmony.Patch(forget, prefix: new HarmonyMethod(typeof(ChampionsSplitAudioPoolFix), "ReleaseDetachedSources"));
                harmony.Patch(departure, prefix: new HarmonyMethod(typeof(ChampionsSplitAudioPoolFix), "EndGuestAudio"));
                log.LogInfo("Champions split-screen sound pool fix ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Champions split-screen sound pool fix could not start. " + error);
            }
        }

        private static IEnumerable<CodeInstruction> UsePlaybackSource(IEnumerable<CodeInstruction> code)
        {
            var instructions = code.ToList();
            var matches = instructions.Where(i =>
            {
                var method = i.operand as MethodInfo;
                return (i.opcode == OpCodes.Call || i.opcode == OpCodes.Callvirt) &&
                    method != null && method.DeclaringType == typeof(Component) &&
                    method.Name == "GetComponent" && method.IsGenericMethod &&
                    method.GetGenericArguments().SequenceEqual(new[] { typeof(AudioSource) }) &&
                    method.GetParameters().Length == 0;
            }).ToArray();
            if (matches.Length != 1) throw new InvalidOperationException("Expected one Champions playback-source lookup.");
            matches[0].opcode = OpCodes.Call;
            matches[0].operand = AccessTools.DeclaredMethod(typeof(ChampionsSplitAudioPoolFix), "PlaybackSource");
            return instructions;
        }

        private static AudioSource PlaybackSource(SplitableSoundSource sound)
        {
            // Outward deliberately destroys the original component when it
            // switches to individual AudioSources for the two listeners.
            if (!isSplit(sound)) return sound.GetComponent<AudioSource>();
            var sources = sound.RealSoundsPerListener;
            if (sources == null || sources.Count == 0) return null;
            for (int i = 0; i < sources.Count; i++)
            {
                var voice = sources.Values[i];
                if (!voice || !voice.clip) return null;
            }
            return sources.Values[0];
        }

        private static void ReleaseDetachedSources(GlobalAudioManager manager, GlobalAudioManager.Sounds sound)
        {
            if (!manager) return;
            var sounds = (DictionaryExt<GlobalAudioManager.Sounds, List<SplitableSoundSource>>)instances.GetValue(manager);
            List<SplitableSoundSource> pool;
            if (sounds == null || !sounds.TryGetValue(sound, out pool) || pool == null) return;
            foreach (var entry in pool)
            {
                if (!entry || !isSplit(entry) || entry.RealSoundsPerListener == null) continue;
                foreach (var voice in entry.RealSoundsPerListener.Values)
                {
                    // Split voices are owned by this sound but parented to the
                    // listeners. Forget destroys the sound's root separately.
                    if (voice && voice.gameObject != entry.gameObject) UnityEngine.Object.Destroy(voice.gameObject);
                }
            }
        }

        private static void EndGuestAudio(SplitScreenManager __instance, SplitPlayer __0)
        {
            if (Global.IsApplicationClosing || __0 == null || __0.RewiredID != 1 || __instance.LocalPlayerCount != 2)
                return;
            var manager = Global.AudioManager;
            // Native player removal can complete synchronously, reducing the
            // count before the game's post-removal check. Restore one listener
            // while the guest's camera and both of its audio voices are alive.
            if (manager && manager.SplitActive) manager.SplitActive = false;
        }
    }
}
