using System;
using System.IO;
using BepInEx;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    [BepInPlugin("Outwardz.AetherialEndeavorsFixes.Runtime", "Aetherial Endeavors Fixes Runtime", "0.1.61")]
    [BepInDependency("modifamorphic.outward.transmorphic", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.sinai.SideLoader", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("johbenji.npcweapons", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Elatt.Champions", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.merofos.outward.runicarsenal", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("zenethian.holdtoaimbows", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.spencer4792.bankofaurai", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(FastLoadSession.PluginId, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(SharedRecipeCoop.PluginId, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class RuntimePlugin : BaseUnityPlugin
    {
        static bool enabledRepair;
        static BepInEx.Logging.ManualLogSource log;
        void OnApplicationQuit() { AudioTransitionDiagnostics.Quitting = true; }
        void Update() { PlateauMusicProbe.Tick(); }
        void Start()
        {
            ReportedGameplayFixes.Install(Logger);
            ProjectileAndBackpackFixes.Install(Logger);
            RoutineModDiagnostics.Install(Paths.PluginPath, Logger);
            PackSetup059.Install(Logger);
            RespecMerchantFix.Install(Logger);
            TownStartingPoses.Install(Logger);
            SynchronizedNpcThreadFix.Install(Paths.ManagedPath, Logger);
            MonsoonLoreWalkerSpawnFix.Install(Logger);
            SharedRecipeCoop.Install(this, Logger);
            RemoteExplorerLanternPose.Install(Paths.ManagedPath, Logger);
            SpellslingerHitFix.Install(Paths.ManagedPath, Logger);
            InfusionParticleBindingFix.Install(Paths.ManagedPath, Logger);
            ReportedBergGuards.Install(Paths.ManagedPath, Logger);
            OnHitActorLifetimeFix.Install(Paths.ManagedPath, Logger);
            LocalCoopOwnership.Install(Paths.ManagedPath, Logger);
            LocalCoopOverlays.Install(Paths.ManagedPath, Logger);
            CrusaderTrainerFactionFix.Install(Paths.ManagedPath, Logger);
            MinimapSceneLifetimeFix.Install(Paths.ManagedPath, Logger);
            SharedStashCompatibility.Install(Paths.ManagedPath, Logger);
        }
        void Awake()
        {
            log = Logger;
            Logger.LogInfo("Running fixes runtime " + typeof(RuntimePlugin).Assembly.GetName().Version);
            FastLoadSession.Install(Config, Logger);
            FoliageThreadRegistryRepair.Install(Logger);
            FoliagePoolLookupRepair.Install(Logger);
            VegetationStudioLookupRepair.Install(Paths.ManagedPath, Logger);
            gameObject.AddComponent<NavigationDiagnostics>().Log = Logger;
            // A locked or unreadable XML definition only affects the Thief repair.
            try { enabledRepair = HasSupportedThief(Paths.PluginPath); }
            catch (Exception error)
            {
                enabledRepair = false;
                Logger.LogWarning("Thief equipment definition check failed. " + error.Message);
            }
            DonorSceneFixes.Initialize(Paths.PluginPath, Paths.ManagedPath, Logger);
            try { JadeLichNavigationRetryFix.Install(Paths.ManagedPath, Logger); }
            catch (Exception error) { Logger.LogWarning("Jade Lich navigation setup failed. " + error.Message); }
            try
            {
                new Harmony("Outwardz.AetherialEndeavorsFixes.Runtime").PatchAll(typeof(RuntimePlugin).Assembly);
                Logger.LogInfo(enabledRepair ? "Thief equipment fix ready." : "Thief equipment fix inactive: supported repaired definition not found.");
            }
            catch (Exception ex) { enabledRepair = false; Logger.LogError("Runtime patches could not start: " + ex); }
            LanternLifetimeFix.Install(Paths.ManagedPath, Logger);
            TrainerIdentityFix.Install(Paths.ManagedPath, Logger);
            HarmattanLeoPlacementFix.Install(Logger);
            PlateauArrivalDiagnostics.Install(this, Paths.ManagedPath, Logger);
            PlateauCompatibility.Install(Paths.ManagedPath, Logger);
            FreshCharacterHud.Install(Paths.ManagedPath, Logger);
            FollowupRepairs058.Install(this, Paths.ManagedPath, Logger);
            ExtraRepairs058.Install(Paths.ManagedPath, Logger);
            BergTrainerIdentityFix.Install(Paths.ManagedPath, Logger);
            MendicantsCompatibility.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            RunicBarrierCompatibility.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            LeylineRuneCompatibility.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            AudioTransitionDiagnostics.Install(Paths.ManagedPath, Logger);
            BunshinLifetimeFix.Install(Paths.ManagedPath, Logger);
            ChampionsAudioLifetimeFix.Install(Paths.ManagedPath, Logger);
            ChampionsAmbientMusicFix.Install(Logger);
            ChampionsSplitAudioPoolFix.Install(Paths.ManagedPath, Logger);
            ReportedStartupDataFix.Install(Logger);
            GatheringNotificationFix.Install(Paths.ManagedPath, Logger);
            BasicInteractionLifetimeFix.Install(Paths.ManagedPath, Logger);
            QuickSlotLoadFix.Install(Paths.ManagedPath, Logger);
            SerializedStatusLookupFix.Install(Paths.ManagedPath, Logger);
            JoinSynchronizationFix.Install(Paths.ManagedPath, Logger);
            HomingProjectileTargetFix.Install(Paths.ManagedPath, Logger);
            SceneExitFix.Install(Paths.ManagedPath, Logger);
            DefeatScenarioStateFix.Install(Paths.ManagedPath, Logger);
            EffectTypeRegistrationFix.Install(Paths.ManagedPath, Logger);
            AbrassarCommutatorIdentityFix.Install(Paths.ManagedPath, Logger);
            ShellHorrorCoopStatsFix.Install(Paths.ManagedPath, Logger);
            AbrassarShellHorrorLifetimeFix.Install(Paths.ManagedPath, Logger);
            ChampionsRolandQuestFix.Install(Paths.ManagedPath, Logger);
            SceneInteractionIdentityFix.Install(Paths.ManagedPath, Logger);
            ClonedCharacterComponentFix.Install(Logger);
            HeroicPeacemakerFootprintsFix.Install(Paths.ManagedPath, Logger);
            GrenadeImpactLaunchFix.Install(Paths.ManagedPath, Logger);
            PressurePlateInitializationFix.Install(Paths.ManagedPath, Logger);
            AiHostilityTrackingFix.Install(Paths.ManagedPath, Logger);
            SaveSnapshotPathFix.Install(Paths.ManagedPath, Logger);
            OrstenStockFix.Install(Logger);
            ShopFocusLifetimeFix.Install(Paths.ManagedPath, Logger);
            FrozenVanguardAvatarIconFix.Install(Logger);
            TrainerPrerequisiteFix.Install(Paths.PluginPath, Logger);
            ReportedInfusionFixes.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            MassaAlbaCompatibility.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            DisintegrateCompatibility.Install(Logger);
            if (AccessTools.TypeByName("SideLoader.SLPacks.SLPackManager") != null)
            {
                OptionalClassfixesContent.Install(Logger);
                BlackroseCookingMasterFix.Install(Logger);
            }
            FoodSpeedRestFix.Install(Logger);
            OrnatePistolForgeFireFix.Install(Logger);
            ElementalArmoryRecipeCompatibility.Install(Logger);
            ReportedRecipeCompatibility.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            TransmorphicVisualPoolFix.Install(Paths.ManagedPath, Logger);
            EquipmentAttachmentFix.Install(Paths.ManagedPath, Logger);
            DjinnChakramPoseFix.Install(Paths.ManagedPath, Logger);
            if (AccessTools.TypeByName("SideLoader.SL_Item") != null)
                EnergeticOverloadAnimationFix.Install(Paths.ManagedPath, Logger);
            PolearmGuardGripFix.Install(Paths.ManagedPath, Logger);
            RunicChakramVisibilityFix.Install(Paths.ManagedPath, Logger);
            NpcWeaponDropNameFix.Install(Paths.ManagedPath, Logger);
            ChampionsTextureSlotFix.Install(Paths.ManagedPath, Logger);
            ReportedRuntimeLifetimeFixes.Install(Paths.ManagedPath, Logger);
            SceneRetentionFix.Install(Paths.ManagedPath, Logger);
            SplitScreenCompatibility.Install(Paths.ManagedPath, Logger);
            BladefallBoonFix.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            AvatarPrerequisiteCleanup.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            AvatarEarthnationImpactFix.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            FeatherweightTagFix.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            WarlockSigilFallback.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            AvatarBoonReferenceFix.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            WarlockProtectionFix.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            WarlockDevourSoulMana.Install(Paths.ManagedPath, Logger);
            NinjutsuAttackFix.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            BladefallDamageSourceFix.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            GoldenVowBoonFix.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            AnimationEventCopyFix.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            StatusActivationVisualFix.Install(Paths.ManagedPath, Logger);
            ImpactResistanceCap.Install(Paths.ManagedPath, Logger);
            SpellbindVisualOwnershipFix.Install(Paths.ManagedPath, Logger);
            JinxVisualFix.Install(Logger);
            QuickDrawStatusDataFix.Install(Paths.PluginPath, Paths.ManagedPath, Logger);
            gameObject.AddComponent<StartupOptimizer>().Initialize(Logger, Config);
        }
        [HarmonyPatch(typeof(Character), "SpellCast", new Type[0])]
        static class CastingContext
        {
            static string scene;
            static readonly System.Collections.Generic.HashSet<string> seen = new System.Collections.Generic.HashSet<string>();
            // A void prefix only records context; the original cast always runs.
            static void Prefix(Character __instance, UnityEngine.GameObject ___m_castingEventReceiver, Skill ___m_lastUsedSkill)
            {
                if (___m_castingEventReceiver || !__instance || log==null) return;
                try
                {
                    string current=SceneManagerHelper.ActiveSceneName;
                    if (current!=scene) {scene=current;seen.Clear();}
                    string skill=___m_lastUsedSkill ? ___m_lastUsedSkill.ItemID+" / "+___m_lastUsedSkill.name : "none";
                    string key=__instance.GetInstanceID()+" / "+skill;
                    if (seen.Count>=24 || !seen.Add(key)) return;
                    log.LogInfo("Casting diagnostic: scene="+current+", actor="+__instance.name+", last skill="+skill+", position="+__instance.transform.position+". Animation has no casting receiver; no cast was changed or replayed.");
                }
                catch (Exception ex) { log.LogWarning("Casting diagnostic failed: "+ex); }
            }
        }
        [HarmonyPatch(typeof(ResourcesPrefabManager), "GetStatusEffectPrefab", new Type[] { typeof(string) })]
        static class StatusLookupContext
        {
            static readonly System.Collections.Generic.HashSet<string> seen = new System.Collections.Generic.HashSet<string>();
            // Observe the known unresolved lookups once each. Never replace a
            // returned status or suppress the game's existing error.
            static void Postfix(string __0, StatusEffect __result)
            {
                if (__result || log==null) return;
                if (__0!="Infuse Blood" && __0!="Infuse Light" && __0!="alchemicalExpansion-lifeRegeneration" && __0!="alchemicalExpansion-manaRegeneration" && __0!="alchemicalExpansion-unstableFlameEffect" && __0!="alchemicalExpansion-SpeedUp25" && __0!="CallElements") return;
                try
                {
                    if (!seen.Add(__0)) return;
                    log.LogInfo("Status lookup diagnostic: "+__0+" was not registered when requested. Caller: "+new System.Diagnostics.StackTrace(1,false));
                }
                catch (Exception ex) { log.LogWarning("Status lookup diagnostic failed: "+ex); }
            }
        }
        static bool HasSupportedThief(string directory)
        {
            string[] files, children;
            try
            {
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) return false;
                files = Directory.GetFiles(directory, "-30442_ Thief.xml");
                children = Directory.GetDirectories(directory);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            foreach (string file in files)
            {
                try
                {
                    if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) continue;
                    if (RuntimeFiles.Identity(file) == RuntimeKnown.ThiefHash) return true;
                }
                catch (IOException ex) { if (log != null) log.LogWarning("Skipped unreadable Thief definition. " + ex.Message); }
                catch (UnauthorizedAccessException ex) { if (log != null) log.LogWarning("Skipped inaccessible Thief definition. " + ex.Message); }
            }
            foreach (string child in children)
            {
                if (child.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) || child.EndsWith(".old", StringComparison.OrdinalIgnoreCase)) continue;
                if (HasSupportedThief(child)) return true;
            }
            return false;
        }
        [HarmonyPatch(typeof(CharacterStats), "UpdateEquipmentStats")]
        static class EquipmentRefresh
        {
            static void Postfix(CharacterStats __instance, Character ___m_character, Stat ___m_detectability, Stat ___m_visualDetectability)
            {
                if (!enabledRepair) return;
                try { ThiefEquipment.Refresh(__instance, ___m_character, ___m_detectability, ___m_visualDetectability); }
                catch (Exception ex) { log.LogError("Thief equipment update failed: " + ex); }
            }
        }
    }
}

