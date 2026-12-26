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
    internal static class OptionalClassfixesContent
    {
        private const string WeaponryPack = "weaponryandenchantments_additions";
        private const string PearlbirdTag = "Pearlbird";
        private static readonly int[] PearlbirdMasks = { 3000250, 3000251, 3000252 };
        private const int MysticFire = -23272;
        private const int Ethereal = -35161;
        private const int Smoke = -35135;
        private const string AddonPack = "feykat-ElementalArmoryStormcancerAddon";
        private const string PassiveManaFamily = "2jLVB8QaMUyeLfhdZWrVgg";
        private const string HandFamilyPrefix = "AetherialEndeavors.ElementalArmory.";
        private static readonly string[] SoulTags =
            { "Firesoul", "Frostsoul", "Decaysoul", "Electricsoul", "Etherealsoul", "Physicalsoul" };
        private static readonly string[] HandStatuses =
            { "EtherealHands", "FrostHands", "FireHands", "DecayHands", "LightHands", "SmokeHands", "WindHands", "BloodHands" };
        private static Func<SideLoader.Model.ContentTemplate, string> packName;
        private static ManualLogSource log;

        internal static void Install(ManualLogSource logger)
        {
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.OptionalClassfixesContent");
            try
            {
                log = logger;
                var method = AccessTools.DeclaredMethod(typeof(SLPackManager), "LoadPackCategory");
                var applyStatus = AccessTools.DeclaredMethod(typeof(SL_StatusEffect), "Internal_ApplyTemplate",
                    new[] { typeof(StatusEffect) });
                packName = (Func<SideLoader.Model.ContentTemplate, string>)Delegate.CreateDelegate(
                    typeof(Func<SideLoader.Model.ContentTemplate, string>),
                    AccessTools.PropertyGetter(typeof(SideLoader.Model.ContentTemplate), "SerializedSLPackName"));
                harmony.Patch(method,
                    postfix: new HarmonyMethod(typeof(OptionalClassfixesContent), "SupplyMissingContent"));
                harmony.Patch(applyStatus,
                    prefix: new HarmonyMethod(typeof(OptionalClassfixesContent), "SeparateHandStatusFamily"));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(StatusEffect), "LoadNetworkData", new[] { typeof(string[]) }),
                    postfix: new HarmonyMethod(typeof(OptionalClassfixesContent), "RestoreEmptyHandEffectData"));
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Optional Classfixes content repair could not start. " + error);
            }
        }

        private static void SeparateHandStatusFamily(SL_StatusEffect __instance)
        {
            int index = -70200 - __instance.NewStatusID;
            var family = __instance.BindFamily;
            if (index < 0 || index >= HandStatuses.Length || __instance.StatusIdentifier != HandStatuses[index] ||
                packName(__instance) != AddonPack || __instance.FamilyMode != StatusEffect.FamilyModes.Bind ||
                family == null || family.UID != PassiveManaFamily)
                return;

            // These templates have different effect data and cannot share a stack with each other
            // or with passive mana regeneration.
            family.UID = HandFamilyPrefix + __instance.StatusIdentifier;
            family.Name = __instance.StatusIdentifier;
        }

        private static void RestoreEmptyHandEffectData(StatusEffect __instance, List<StatusData> ___m_statusStack)
        {
            if (!HandStatuses.Contains(__instance.IdentifierName))
                return;

            // Imbue effects can serialize with no saved fields. On load the game reads the
            // empty payload as zero effects even though the status template still expects them.
            foreach (var stack in ___m_statusStack)
            {
                if (stack.EffectsData.Length == 0)
                    stack.EffectsData = new StatusData(__instance.StatusData).EffectsData;
            }
        }

        private static void SupplyMissingContent(List<SLPack> __0, SLPackCategory __1)
        {
            try
            {
                if (__1 is TagCategory && __0.Any(pack => pack.Name == "johbenji-npcweapons" ||
                    pack.Name == "Weapon Balance Patch" || pack.Name == "weaponryandenchantments_additions" ||
                    pack.Name == "feykat-ElementalArmory" || pack.Name == AddonPack))
                {
                    var missing = SoulTags.Where(name => CustomTags.GetTag(name, false) == Tag.None).ToArray();
                    foreach (var name in missing) RegisterTag(name);
                    if (missing.Length != 0)
                        log.LogInfo("Registered missing elemental soul tags requested by weapon mods.");
                }
                if (__1 is TagCategory)
                {
                    if (__0.Any(pack => pack.Name == "MEROFOS-Craftable Runic Blades") &&
                        CustomTags.GetTag("Sword", false) == Tag.None)
                        RegisterTag("Sword");
                    if (__0.Any(pack => pack.Name == WeaponryPack) &&
                        CustomTags.GetTag(PearlbirdTag, false) == Tag.None)
                    {
                        RegisterTag(PearlbirdTag);
                        log.LogInfo("Registered the Pearlbird equipment tag for Phoenix and Murmure.");
                    }
                }
                if (__1 is ItemCategory && __0.Any(pack => pack.Name == WeaponryPack) &&
                    !__0.Any(pack => pack.Name == "Armor_Typing_Tags"))
                    RestorePearlbirdMaskTags();

                var statuses = __1 as StatusCategory;
                if (statuses == null) return;
                if (__0.Any(pack => pack.Name == "curseddiseases"))
                {
                    // Install before SideLoader binds Awaken Memories' bow and offhand effects.
                    RegisterImbue(statuses, 217, MysticFire, "Mystic Fire Imbue",
                        "Weapon deals some Fire Damage and inflicts Burning and Blaze on enemies.",
                        Buildup("Burning", 49f), Buildup("Blaze", 23f), Damage(DamageType.Types.Fire, 17f, 0.2f, 0.2f));
                }
                if (__0.Any(pack => pack.Name == AddonPack))
                {
                    RegisterImbue(statuses, 223, Ethereal, "Ethereal Imbue", "Weapon deals some Ethereal Damage.",
                        Damage(DamageType.Types.Ethereal, 5f, 1.1f, 1f));
                    RegisterImbue(statuses, 252, Smoke, "Smoke Imbue", "Weapon deals some Physical Damage.",
                        Damage(DamageType.Types.Physical, 5f, 1.1f, 1f));
                }
            }
            catch (Exception error)
            {
                log.LogWarning("Could not supply missing Classfixes content. " + error);
            }
        }

        private static void RegisterTag(string name)
        {
            new SL_TagDefinition { TagName = name, OptionalTagUID = name }.CreateTag();
        }

        private static void RestorePearlbirdMaskTags()
        {
            var tag = CustomTags.GetTag(PearlbirdTag, false);
            if (tag == Tag.None) return;

            // Match only the three masks that Armor Typing Tags would tag.
            // Keep each prefab's existing tag selectors.
            foreach (int id in PearlbirdMasks)
            {
                var mask = ResourcesPrefabManager.Instance.GetItemPrefab(id);
                if (mask && !mask.HasTag(tag))
                    CustomItems.SetItemTags(mask, new[] { PearlbirdTag }, false);
            }
        }

        private static void RegisterImbue(StatusCategory statuses, int target, int id, string name, string description,
            params SL_Effect[] effects)
        {
            if (References.RPM_EFFECT_PRESETS.ContainsKey(id) || !References.RPM_EFFECT_PRESETS.ContainsKey(target))
                return;
            var imbue = new SL_ImbueEffect
            {
                TargetStatusID = target,
                NewStatusID = id,
                Name = name,
                Description = description,
                EffectBehaviour = EditBehaviours.Destroy,
                Effects = new[] { new SL_EffectTransform { TransformName = "Effects", Effects = effects } }
            };
            statuses.ApplyTemplate(imbue);
            statuses.Internal_AllCurrentTemplates.Add(imbue);
            log.LogInfo("Registered optional Classfixes preset " + name + " (" + id + ").");
        }

        private static SL_WeaponDamage Damage(DamageType.Types type, float flat, float multiplier, float impact)
        {
            return new SL_WeaponDamage
            {
                SyncType = Effect.SyncTypes.Everyone,
                OverrideCategory = EffectSynchronizer.EffectCategories.Hit,
                Damage = new List<SL_Damage> { new SL_Damage { Damage = flat, Type = type } },
                Damages_AI = new List<SL_Damage>(),
                HitInventory = true,
                OverrideType = type,
                Damage_Multiplier = multiplier,
                Damage_Multiplier_Kback = -1f,
                Damage_Multiplier_Kdown = -1f,
                Impact_Multiplier = impact,
                Impact_Multiplier_Kback = -1f,
                Impact_Multiplier_Kdown = -1f
            };
        }

        private static SL_AddStatusEffectBuildUp Buildup(string status, float amount)
        {
            return new SL_AddStatusEffectBuildUp
            {
                SyncType = Effect.SyncTypes.OwnerSync,
                OverrideCategory = EffectSynchronizer.EffectCategories.Hit,
                StatusEffect = status,
                Buildup = amount,
                BuildUpMultiplier = 1f
            };
        }
    }
}
