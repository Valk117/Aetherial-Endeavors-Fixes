using System;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class EquipmentAttachmentFix
    {
        private const float SettleSeconds = 0.25f;
        private static readonly Quaternion MainHandRotation = Quaternion.Euler(180f, 0f, 0f);
        private static readonly ConditionalWeakTable<Character, Pending> Checks =
            new ConditionalWeakTable<Character, Pending>();

        private sealed class Pending
        {
            internal ItemVisual Main, OffHand;
            internal float MainSince, OffHandSince;
        }

        internal static void Install(string managed, ManualLogSource logger)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.EquipmentAttachment");
            try
            {
                var update = AccessTools.DeclaredMethod(typeof(Character), "LateUpdate", Type.EmptyTypes);
                if (update == null) throw new MissingMethodException("Character.LateUpdate");
                harmony.Patch(update, postfix: new HarmonyMethod(typeof(EquipmentAttachmentFix), "AfterAnimation"));
                logger.LogInfo("Player equipment attachment recovery ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Player equipment attachment recovery could not start. " + error);
            }
        }

        private static void AfterAnimation(Character __instance)
        {
            if (!__instance.IsLocalPlayer || __instance.IsAI) return;
            var loader = NetworkLevelLoader.Instance;
            if (!loader || !loader.IsOverallLoadingDone || loader.IsGameplayLoading || loader.IsGameplayPaused ||
                !__instance.Alive || !__instance.Initialized || !__instance.AnimatorInitialized ||
                !__instance.InLocomotion || !__instance.NextIsLocomotion || __instance.Dodging ||
                __instance.Blocking || __instance.IsCasting ||
                __instance.LocomotionAction || __instance.CurrentSpellCast != Character.SpellCastType.NONE)
            {
                Checks.Remove(__instance);
                return;
            }

            var inventory = __instance.Inventory;
            if (!inventory || !inventory.Equipment)
            {
                Checks.Remove(__instance);
                return;
            }

            var pending = Checks.GetOrCreateValue(__instance);
            var right = inventory.GetMatchingEquipmentSlot(EquipmentSlot.EquipmentSlotIDs.RightHand);
            var main = right ? right.VisualSlot as MainHandVisualSlot : null;
            var weapon = __instance.CurrentWeapon;
            if (main && weapon && right.EquippedItem == weapon && __instance.Sheathed)
            {
                Transform socket = weapon.TwoHanded
                    ? (weapon.TwoHand == Equipment.TwoHandedType.TwoHandedLeft ? main.TwoHandedLeftTrans : main.SheathedTwoHandTrans)
                    : main.SheathedTrans;
                Recover(__instance, main, weapon, socket, MainHandRotation, true, ref pending.Main, ref pending.MainSince);
            }
            else pending.Main = null;

            var left = inventory.GetMatchingEquipmentSlot(EquipmentSlot.EquipmentSlotIDs.LeftHand);
            var held = __instance.LeftHandEquipment;
            var chakram = held as Weapon;
            var offHand = left ? left.VisualSlot as LeftHandVisualSlot : null;
            if (offHand && held && left.EquippedItem == held && !held.TwoHanded &&
                (held.IKType == Equipment.IKMode.Lexicon || (chakram && chakram.Type == Weapon.WeaponType.Chakram_OH)))
                Recover(__instance, offHand, held, offHand.transform, Quaternion.identity, false,
                    ref pending.OffHand, ref pending.OffHandSince);
            else pending.OffHand = null;
        }

        private static void Recover(Character holder, VisualSlot slot, Equipment item, Transform socket,
            Quaternion rotation, bool mainHand, ref ItemVisual pending, ref float since)
        {
            ItemVisual visual = slot.CurrentVisual;
            if (!socket || !visual || visual != item.EquippedVisuals || !visual.gameObject.activeInHierarchy ||
                item.IsBeingTaken || item.IsBeingThrown || item.OwnerCharacter != holder ||
                (visual.SmoothMove && !visual.SmoothMove.MoveDone))
            {
                pending = null;
                return;
            }

            Transform model = visual.transform;
            Transform parent = model.parent;
            var main = slot as MainHandVisualSlot;
            // Limit reattachment to the native hand sockets and the holder's root.
            // A mod may intentionally attach a visual below a different anchor.
            if (!parent || (parent != socket && parent != slot.transform && parent != holder.transform &&
                (!main || (parent != main.SheathedTrans && parent != main.SheathedTwoHandTrans && parent != main.TwoHandedLeftTrans))))
            {
                pending = null;
                return;
            }
            bool wrongParent = parent != socket;
            bool offHandOffset = !mainHand &&
                (model.localPosition.sqrMagnitude > 0.0036f || Quaternion.Angle(model.localRotation, rotation) > 12f);
            if (!wrongParent && !offHandOffset)
            {
                pending = null;
                return;
            }
            if (pending != visual)
            {
                pending = visual;
                since = Time.time;
                return;
            }
            if (Time.time - since < SettleSeconds) return;

            if (wrongParent) model.SetParent(socket, false);
            model.localPosition = Vector3.zero;
            model.localRotation = rotation;
            pending = null;
        }
    }
}

