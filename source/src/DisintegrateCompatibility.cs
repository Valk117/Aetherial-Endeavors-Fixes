using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using SideLoader;
using SideLoader.SLPacks;
using SideLoader.SLPacks.Categories;

namespace AetherialEndeavorsFixes
{
    internal static class DisintegrateCompatibility
    {
        private const string StatusName = "Disintegrate";
        private const int StatusId = -23032;
        private static ManualLogSource log;

        internal static void Install(ManualLogSource logger)
        {
            var manager = AccessTools.TypeByName("SideLoader.SLPacks.SLPackManager");
            if (manager == null) return;

            try
            {
                log = logger;
                var loadCategory = AccessTools.DeclaredMethod(manager, "LoadPackCategory");
                if (loadCategory == null) throw new MissingMethodException(manager.FullName, "LoadPackCategory");
                new Harmony("Outwardz.AetherialEndeavorsFixes.Disintegrate").Patch(loadCategory,
                    postfix: new HarmonyMethod(typeof(DisintegrateCompatibility), "SupplyMissingStatus"));
            }
            catch (Exception error)
            {
                logger.LogWarning("Disintegrate compatibility could not start. " + error);
            }
        }

        private static void SupplyMissingStatus(List<SLPack> __0, SLPackCategory __1)
        {
            var statusCategory = __1 as StatusCategory;
            if (statusCategory == null || References.RPM_STATUS_EFFECTS.ContainsKey(StatusName) ||
                !__0.Any(pack => pack.Name == "weaponryandenchantments_additions" || pack.Name == "curseddiseases"))
                return;

            if (References.RPM_EFFECT_PRESETS.ContainsKey(StatusId))
            {
                log.LogWarning("Disintegrate compatibility found another effect using ID " + StatusId + ".");
                return;
            }

            try
            {
                // SideLoader has loaded the installed statuses and has yet to bind weapon effects.
                var status = CreateStatus();
                statusCategory.ApplyTemplate(status);
                statusCategory.Internal_AllCurrentTemplates.Add(status);
                log.LogInfo("Registered fallback Disintegrate for the weapon hit effects.");
            }
            catch (Exception error)
            {
                log.LogWarning("Could not register fallback Disintegrate. " + error);
            }
        }

        private static SL_StatusEffect CreateStatus()
        {
            return new SL_StatusEffect
            {
                TargetStatusIdentifier = "Burning",
                NewStatusID = StatusId,
                StatusIdentifier = StatusName,
                Name = StatusName,
                Description = "Take Ethereal Damage every second.",
                Lifespan = 20,
                RefreshRate = 1,
                Purgeable = true,
                Priority = 1,
                IgnoreBarrier = true,
                BuildupRecoverySpeed = 3,
                IgnoreBuildupIfApplied = false,
                AmplifiedStatusIdentifier = "",
                RemoveRequiredStatus = false,
                NormalizeDamageDisplay = false,
                DisplayedInHUD = true,
                IsHidden = false,
                IsMalusEffect = true,
                DelayedDestroyTime = 0,
                ActionOnHit = StatusEffect.ActionsOnHit.None,
                FamilyMode = StatusEffect.FamilyModes.Bind,
                BindFamily = new SL_StatusEffectFamily
                {
                    UID = StatusName,
                    Name = StatusName,
                    StackBehaviour = StatusEffectFamily.StackBehaviors.Override,
                    MaxStackCount = -1,
                    LengthType = StatusEffectFamily.LengthTypes.Short
                },
                PlayFXOnActivation = false,
                VFXInstantiationType = StatusEffect.FXInstantiationTypes.None,
                SpecialSFX = GlobalAudioManager.Sounds.NONE,
                PlaySpecialFXOnStop = false,
                EffectBehaviour = EditBehaviours.Destroy,
                Effects = new[]
                {
                    new SL_EffectTransform
                    {
                        TransformName = "Effects",
                        Effects = new SL_Effect[]
                        {
                            new SL_PunctualDamage
                            {
                                SyncType = Effect.SyncTypes.Everyone,
                                Damage = new List<SL_Damage> { new SL_Damage { Damage = 2, Type = DamageType.Types.Ethereal } },
                                Damages_AI = new List<SL_Damage> { new SL_Damage { Damage = 3, Type = DamageType.Types.Ethereal } }
                            }
                        }
                    }
                }
            };
        }
    }
}
