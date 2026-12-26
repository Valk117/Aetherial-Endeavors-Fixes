using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using SideLoader;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class FollowupRepairs058
    {
        private const string Owner = "Outwardz.AetherialEndeavorsFixes.Report058";
        private static ManualLogSource log;
        private static RuntimePlugin host;
        private static FieldInfo busy;
        private static PropertyInfo running;
        private static bool pending;
        private static bool replay;

        private static HarmonyMethod Hook(string name)
        {
            return new HarmonyMethod(typeof(FollowupRepairs058), name);
        }

        internal static void Install(RuntimePlugin plugin, string managed, ManualLogSource logger)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            log = logger;
            host = plugin;
            var core = new Harmony(Owner);
            try
            {
                core.Patch(AccessTools.Method(typeof(StatusEffect), "LoadNetworkData", new[] {typeof(string[])}),
                    postfix: Hook("RestoreSlots"));
                core.Patch(AccessTools.DeclaredMethod(typeof(VFXSystem), "Play"),
                    prefix: Hook("PossessedParticles"));
                core.Patch(AccessTools.DeclaredMethod(typeof(Projectile), "OnAwake"),
                    postfix: Hook("ProjectileParticles"));
                core.Patch(AccessTools.Method(typeof(SplitableSoundSource), "StopSplit"),
                    prefix: Hook("BeforeStopSplit"));
                log.LogInfo("Passive load, projectile particles and split ambience cleanup repairs ready.");
            }
            catch (Exception ex)
            {
                core.UnpatchSelf();
                log.LogWarning("Passive load and split ambience repairs unavailable: " + ex.Message);
            }

            var coe = new Harmony(Owner + ".Champions");
            try
            {
                var prefetch = AccessTools.TypeByName("Champions_of_Elatt.NPCs.AmbushPrefetch");
                if (prefetch == null) return;
                var assembly = prefetch.Assembly;
                using (var stream = File.OpenRead(assembly.Location))
                using (var sha = SHA256.Create())
                {
                    var hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                    if (hash != ChampionsKnown.Hash110 && hash != ChampionsKnown.Hash110Fixed) return;
                }
                busy = AccessTools.Field(prefetch, "_busy");
                running = AccessTools.Property(assembly.GetType("Champions_of_Elatt.NPCs.EnemyDonorHarvest", true), "Running");
                if (busy == null || busy.FieldType != typeof(bool) || running == null || running.PropertyType != typeof(bool))
                    throw new MissingMemberException("Champions menu prefetch state");
                var trainer = assembly.GetType("Champions_of_Elatt.NPCs.SL_DialogueTrainer", true);
                var visuals = assembly.GetType("Champions_of_Elatt.Paladin.VFXPlayer", true);
                coe.Patch(AccessTools.DeclaredMethod(trainer, "ApplyToCharacter"), prefix: Hook("BeforeTrainer"));
                coe.Patch(AccessTools.Method(visuals, "ForcePlayVisuals"), prefix: Hook("BeforeVisuals"));
                coe.Patch(AccessTools.Method(typeof(MainScreen), "ShowCharacterCreation", new[]{typeof(bool)}),
                    prefix: Hook("BeforeCreation"));
                coe.Patch(AccessTools.Method(typeof(CharacterUI), "OnSaveSelected", new[]{typeof(CharacterSave)}),
                    prefix: Hook("BeforeSelect"));
                InstallGuideAudio(assembly);
                log.LogInfo("Champions title prefetch, Astora and Sacred Weapon visual repairs ready.");
            }
            catch (Exception ex)
            {
                coe.UnpatchSelf();
                log.LogWarning("Champions follow-up repairs unavailable: " + ex.Message);
            }
        }

        // StatusData.ToNetworkData omits LEADING empty effects. Decode the intact suffix
        // against these specific passive signatures. Keep native serialization, timers and UIDs.
        private static void RestoreSlots(StatusEffect __instance, List<StatusData> ___m_statusStack)
        {
            if (!__instance.IsHidden || ___m_statusStack == null || __instance.StatusData == null) return;
            int expected, retained;
            switch (__instance.IdentifierName)
            {
                case "Repair Matrix": expected = 5; retained = 0; break;
                case "KillerInstinct": expected = 1; retained = 0; break;
                case "AssassinsMark": expected = 2; retained = 1; break;
                default: return;
            }
            var template = __instance.StatusData.EffectsData;
            if (template == null || template.Length != expected) return;
            int missing = expected - retained;
            for (int i = 0; i < expected; ++i)
            {
                var values = template[i].Data;
                if (values == null || values.Length != 1 || (i < missing && !string.IsNullOrEmpty(values[0]))) return;
            }
            foreach (var stack in ___m_statusStack)
            {
                if (stack == null || !stack.IsPermanent || !stack.EffectSignature ||
                    stack.EffectSignature.Effects.Count != expected) continue;
                var saved = stack.EffectsData;
                if (saved == null || saved.Length != retained) continue;
                if (retained == 1 && (saved[0].Data == null || saved[0].Data.Length != 1)) continue;
                var padded = new StatusData.EffectData[expected];
                for (int i = 0; i < missing; ++i)
                    padded[i].Data = (string[])template[i].Data.Clone();
                Array.Copy(saved, 0, padded, missing, retained);
                stack.EffectsData = padded;
            }
        }

        // The listener can already have been destroyed by AmbienceZone.OnDestroy.
        // Let vanilla copy the first surviving source and perform all normal cleanup.
        private static void BeforeStopSplit(SplitableSoundSource __instance, bool ___m_split)
        {
            if (!___m_split || !(__instance is AmbienceZoneSoundSource)) return;
            var sources = __instance.RealSoundsPerListener;
            while (sources != null && sources.Count > 0 && !sources.Values[0])
                sources.RemoveAt(0);
        }

        // Both the skill and the status play a copy of the same effect. A "hornet"
        // with no renderer has no triangles to emit from. Use the local emitter
        // transform, leaving the existing motion, duration and material intact.
        private static void PossessedParticles(VFXSystem __instance)
        {
            if (!__instance.name.StartsWith("VFXBoonDecay(Clone)", StringComparison.Ordinal)) return;
            var child = __instance.transform.Find("hornet");
            if (!child) return;
            var particles = child.GetComponent<ParticleSystem>();
            if (!particles) return;
            var shape = particles.shape;
            if (!shape.enabled || shape.shapeType != ParticleSystemShapeType.MeshRenderer ||
                shape.meshShapeType != ParticleSystemMeshShapeType.Triangle || shape.meshRenderer) return;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.1f;
        }

        // These projectile trails reuse weapon particles with no blade to bind to.
        // Give only the unbound triangle emitters a small local source at the projectile.
        private static void ProjectileParticles(Projectile __instance, ParticleSystem ___m_projectileFX)
        {
            if (!___m_projectileFX || !__instance.gameObject.scene.IsValid()) return;
            var name = __instance.name;
            if (!name.StartsWith("ElementalProjectileDecay(Clone)", StringComparison.Ordinal) &&
                !name.StartsWith("ElementalProjectileIce(Clone)", StringComparison.Ordinal) &&
                !name.StartsWith("ElementalProjectilePoison(Clone)", StringComparison.Ordinal)) return;
            foreach (var ps in ___m_projectileFX.GetComponentsInChildren<ParticleSystem>(true))
            {
                var shape = ps.shape;
                if (!shape.enabled || shape.shapeType != ParticleSystemShapeType.MeshRenderer ||
                    shape.meshShapeType != ParticleSystemMeshShapeType.Triangle || shape.meshRenderer ||
                    ps.GetComponent<VFXParticlesOnRenderer>()) continue;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.025f;
            }
        }

        // Guide's watcher runs on the title screen as saved characters are being restored.
        // Let its next normal refresh attach the aura once the destination owns the audio.
        private static Dictionary<string, SplitableSoundSource> guideLoops;
        private static Dictionary<string, GameObject> guideEffects;
        private static Action<string> detachGuide;
        private static FieldInfo preparingLevel;
        private static bool ReadyForGuide()
        {
            var loader = NetworkLevelLoader.Instance;
            // OnLoadStart precedes the autosave. InLoading is still false throughout the fade and save.
            return loader && !loader.InLoading && !(bool)preparingLevel.GetValue(loader) &&
                !loader.IsJoiningWorld && SceneManagerHelper.ActiveSceneName != "MainMenu_Empty" && Global.AudioManager;
        }

        private static void EndGuideLoops(GlobalAudioManager __instance)
        {
            if (Global.IsApplicationClosing || !__instance || __instance != Global.AudioManager ||
                (guideLoops.Count == 0 && guideEffects.Count == 0)) return;
            // The sound follows a persistent character. Return it to the outgoing pool before
            // the pool is destroyed. A later fade must never land on a different manager.
            const GlobalAudioManager.Sounds sound = GlobalAudioManager.Sounds.SFX_SKILL_ForceBubble_Loop;
            var keys = new HashSet<string>(guideEffects.Keys);
            keys.UnionWith(guideLoops.Keys);
            foreach (string key in keys)
            {
                try
                {
                    SplitableSoundSource loop;
                    if (guideLoops.TryGetValue(key, out loop) && loop && loop.Sound == sound)
                    {
                        List<SplitableSoundSource> busySources;
                        if (__instance.BusySounds.TryGetValue(sound, out busySources) && busySources.Contains(loop))
                        {
                            foreach (var voice in loop.RealSoundsPerListener.Values)
                                if (voice) voice.loop = false;
                            __instance.StopSound(sound, loop, 0f, false);
                        }
                        guideLoops.Remove(key);
                    }
                    // Detach releases only the cosmetic effect. Shared Guidance stays in the save.
                    detachGuide(key);
                }
                catch (Exception ex) { log.LogWarning("Could not release a Guide of Winds effect during travel. " + ex.Message); }
            }
        }

        private static void InstallGuideAudio(Assembly assembly)
        {
            var sound = new Harmony(Owner + ".GuideAudio");
            try
            {
                var aura = assembly.GetType("Champions_of_Elatt.Cleric.GuideOfWindsAura", true);
                preparingLevel = AccessTools.DeclaredField(typeof(NetworkLevelLoader), "m_prepingLoadLevel");
                if (preparingLevel == null || preparingLevel.FieldType != typeof(bool))
                    throw new MissingFieldException("NetworkLevelLoader.m_prepingLoadLevel");
                guideLoops = (Dictionary<string, SplitableSoundSource>)AccessTools.Field(aura, "_hum").GetValue(null);
                guideEffects = (Dictionary<string, GameObject>)AccessTools.Field(aura, "_worn").GetValue(null);
                detachGuide = (Action<string>)Delegate.CreateDelegate(typeof(Action<string>),
                    AccessTools.DeclaredMethod(aura, "Detach", new[] { typeof(string) }));
                if (guideLoops == null || guideEffects == null) throw new MissingFieldException("Guide of Winds effects");
                sound.Patch(AccessTools.DeclaredMethod(aura, "Refresh"), prefix: Hook("ReadyForGuide"));
                sound.Patch(AccessTools.DeclaredMethod(typeof(GlobalAudioManager), "OnLoadStart"), prefix: Hook("EndGuideLoops"));
                log.LogInfo("Guide of Winds scene audio repair ready.");
            }
            catch (Exception ex)
            {
                sound.UnpatchSelf();
                log.LogWarning("Guide of Winds scene audio repair inactive. " + ex.Message);
            }
        }

        private static void BeforeTrainer(SL_Character __instance)
        {
            if (__instance.UID == "ChampionsOfElatt_PaladinTrainer" && __instance.SceneToSpawn == "AntiqueField" &&
                __instance.SaveType == CharSaveType.Temporary && __instance.StartingPose == Character.SpellCastType.IdleAlternate)
                __instance.StartingPose = Character.SpellCastType.NONE;
        }

        // Only VFXPlayer's disposable display copy. Never touch the cached blast or a combat cast.
        private static void BeforeVisuals(GameObject __0)
        {
            if (!__0) return;
            bool trap = __0.name == "ToxicBlast_Trap(Clone)(Clone)" || __0.name == "NerveGasBlast_Trap(Clone)(Clone)";
            if (!trap && __0.name != "ChimesReverbBlastSmall(Clone)(Clone)" && __0.name != "ForcePush(Clone)(Clone)") return;
            if (trap)
                foreach (var status in __0.GetComponentsInChildren<AddStatusEffect>(true))
                    if (status) status.enabled = false;
            foreach (var damage in __0.GetComponentsInChildren<PunctualDamage>(true))
                if (damage) damage.enabled = false;
        }

        private static bool InTitle()
        {
            return host && host.isActiveAndEnabled && !Global.IsApplicationClosing && PhotonNetwork.offlineMode &&
                SceneManagerHelper.ActiveSceneName == "MainMenu_Empty" && !DemoManager.DemoIsActive &&
                CharacterManager.Instance && !CharacterManager.Instance.GetFirstLocalCharacter();
        }

        private static bool Fetching(MonoBehaviour loader)
        {
            return (loader && loader.isActiveAndEnabled && (bool)busy.GetValue(loader)) ||
                (bool)running.GetValue(null, null);
        }

        private static bool BeforeCreation(MainScreen __instance, bool __0)
        {
            return AllowStart(__instance, null, null, __0);
        }

        private static bool BeforeSelect(CharacterUI __instance, CharacterSave __0)
        {
            if (__instance.RewiredID != 0 || __0 == null || __0.PSave == null || __0.PSave.NewSave) return true;
            return AllowStart(__instance.MainMenu, __instance, __0, false);
        }

        private static bool AllowStart(MainScreen menu, CharacterUI ui, CharacterSave save, bool hardcore)
        {
            if (replay || !menu || !InTitle()) return true;
            if (pending) return false;
            try
            {
                var loader = UnityEngine.Object.FindObjectOfType(busy.DeclaringType) as MonoBehaviour;
                if (!Fetching(loader)) return true;
                pending = true;
                host.StartCoroutine(FinishPrefetch(loader, menu, ui, save, hardcore));
                return false;
            }
            catch (Exception ex)
            {
                pending = false;
                log.LogWarning("Leaving title request to the game: " + ex.Message);
                return true;
            }
        }

        // Only an already scheduled menu fetch can defer one local selection. No scene
        // loads, network acknowledgements, tutorial input or in-world joins are changed.
        private static IEnumerator FinishPrefetch(MonoBehaviour loader, MainScreen menu, CharacterUI ui,
            CharacterSave save, bool hardcore)
        {
            float start = Time.realtimeSinceStartup;
            bool picker = menu.IsCharacterSelectionMenuDisplayed;
            bool wasVisible = menu.IsDisplayed;
            log.LogInfo("Waiting for Champions enemy models before " + (save == null ? "character creation." : "save selection."));
            try
            {
                do
                {
                    yield return null;
                    if (!menu || !InTitle() || (save != null && (!ui || ui.MainMenu != menu))) yield break;
                    if ((wasVisible && !menu.IsDisplayed) || menu.IsCharacterSelectionMenuDisplayed != picker ||
                        menu.IsOptionMenuDisplayed || menu.IsCreditDisplayed || menu.IsDemoCharacterSelectionDisplayed ||
                        (ui && ui.PendingLoadSave)) yield break;
                    if (Time.realtimeSinceStartup - start >= 60f)
                    {
                        log.LogWarning("Champions menu prefetch timed out. Returning control to the game.");
                        break;
                    }
                }
                while (Fetching(loader));
                if (menu.CurrentCharacterCreationPanel && menu.CurrentCharacterCreationPanel.IsDisplayed) yield break;
                replay = true;
                log.LogInfo("Continuing title selection after " + (Time.realtimeSinceStartup - start).ToString("F1") + "s.");
                if (save != null) ui.OnSaveSelected(save);
                else menu.ShowCharacterCreation(hardcore);
            }
            finally { replay = false; pending = false; }
        }
    }
}