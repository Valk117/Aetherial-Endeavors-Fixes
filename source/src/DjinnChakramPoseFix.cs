using System;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class DjinnChakramPoseFix
    {
        private const float SettleSeconds = 0.25f;
        private const float PoleaxeTransferSeconds = 0.16f;
        private const float PoleaxeRecoverySeconds = 0.12f;
        private static readonly Vector3 HandPosition = new Vector3(-0.03375f, 0.08002f, -0.00243f);
        private static readonly Quaternion HandRotation = Quaternion.Euler(87.243f, 274.074f, 275.908f);
        private static readonly Vector3 HipPosition = new Vector3(-0.19351f, -0.15471f, -0.15393f);
        private static readonly Quaternion HipRotation = Quaternion.Euler(313.830f, 218.732f, 311.915f);
        private static readonly Quaternion WeaponRotation = Quaternion.Euler(180f, 0f, 0f);
        private static readonly int WeaponType = Animator.StringToHash("WeaponType");
        private static readonly int OffHandType = Animator.StringToHash("OffHandType");
        private static readonly ConditionalWeakTable<Character, SettledEquipment> Checks =
            new ConditionalWeakTable<Character, SettledEquipment>();
        private static readonly ConditionalWeakTable<MainHandVisualSlot, PoleaxeTransfer> Transfers =
            new ConditionalWeakTable<MainHandVisualSlot, PoleaxeTransfer>();

        private sealed class PoleaxeTransfer
        {
            internal ItemVisual Visual;
            internal Transform Parent;
            internal Vector3 Position;
            internal Quaternion Rotation;
            internal float Start;
        }

        private sealed class SettledEquipment
        {
            internal Equipment Main, OffHand;
            internal bool Sheathed;
            internal float Since;
            internal float PoleaxeRecoveryStart = -1f;
        }

        internal static void Install(string managed, ManualLogSource logger)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.DjinnChakramPose");
            try
            {
                var update = AccessTools.DeclaredMethod(typeof(Character), "LateUpdate", Type.EmptyTypes);
                var place = AccessTools.DeclaredMethod(typeof(MainHandVisualSlot), "PositionVisuals", Type.EmptyTypes);
                if (update == null || place == null) throw new MissingMethodException("Equipment animation hooks");
                harmony.Patch(place, postfix: new HarmonyMethod(typeof(DjinnChakramPoseFix), "AfterPoleaxeReparent"));
                harmony.Patch(update, postfix: new HarmonyMethod(typeof(DjinnChakramPoseFix), "AfterAnimation"));
                logger.LogInfo("Lexicon, Iron Sword and Giantkind Poleaxe pose and transition recovery ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Equipment pose recovery could not start. " + error);
            }
        }

        private static void AfterPoleaxeReparent(MainHandVisualSlot __instance, EquipmentSlot ___m_linkedEquipmentSlot)
        {
            if (!___m_linkedEquipmentSlot) return;
            var player = ___m_linkedEquipmentSlot.Character;
            var weapon = ___m_linkedEquipmentSlot.EquippedItem as Weapon;
            if (!player || !player.IsLocalPlayer || player.IsAI || !player.Sheathing ||
                !weapon || weapon.ItemID != -40016 || !weapon.TwoHandedRight) return;

            var visual = __instance.CurrentVisual;
            var target = player.Sheathed ? __instance.SheathedTwoHandTrans : __instance.transform;
            if (!target || !IsAttached(___m_linkedEquipmentSlot, weapon, target)) return;
            var transfer = Transfers.GetOrCreateValue(__instance);
            if (transfer.Visual == visual && transfer.Parent == target) return;
            // Native reparenting preserves the world pose. Blend from there in
            // the moving destination's reference frame.
            transfer.Visual = visual;
            transfer.Parent = target;
            transfer.Position = visual.transform.localPosition;
            transfer.Rotation = visual.transform.localRotation;
            transfer.Start = Time.time;
        }

        private static void AfterAnimation(Character __instance)
        {
            var player = __instance;
            if (!player.IsLocalPlayer || player.IsAI) return;

            var weapon = player.CurrentWeapon;
            var offHand = player.LeftHandEquipment;
            bool book = offHand && (offHand.ItemID == 5100500 || offHand.ItemID == -23412) &&
                offHand.IKType == Equipment.IKMode.Lexicon;
            bool poleaxe = weapon && weapon.ItemID == -40016 && weapon.TwoHandedRight;
            bool sword = weapon && weapon.ItemID == 2000010 && !weapon.TwoHanded;
            bool sheathed = player.Sheathed;
            var action = player.CurrentSpellCast;
            bool rightHandInventory = action == Character.SpellCastType.TakeFromBagRight ||
                action == Character.SpellCastType.PutInBagRight;
            bool leftHandInventory = action == Character.SpellCastType.TakeFromBagLeft ||
                action == Character.SpellCastType.PutInBagLeft;
            var loader = NetworkLevelLoader.Instance;
            if ((!book && !poleaxe && !(sword && (sheathed || rightHandInventory))) ||
                !loader || !loader.IsOverallLoadingDone || loader.IsGameplayLoading || loader.IsGameplayPaused ||
                !player.Initialized || !player.AnimatorInitialized || !player.Alive)
            {
                Checks.Remove(player);
                return;
            }

            bool settled = player.InLocomotion && player.NextIsLocomotion && !player.Sheathing &&
                !player.Dodging && !player.Blocking && !player.IsCasting && !player.LocomotionAction &&
                action == Character.SpellCastType.NONE;
            var state = Checks.GetOrCreateValue(player);
            if (!settled || state.Main != weapon || state.OffHand != offHand || state.Sheathed != sheathed)
            {
                state.Main = weapon;
                state.OffHand = offHand;
                state.Sheathed = sheathed;
                state.Since = Time.time;
                state.PoleaxeRecoveryStart = -1f;
            }
            bool settledLongEnough = settled && Time.time - state.Since >= SettleSeconds;

            var inventory = player.Inventory;
            var animator = player.Animator;
            if (!inventory || !inventory.Equipment || !animator || !animator.isHuman) return;
            var right = inventory.GetMatchingEquipmentSlot(EquipmentSlot.EquipmentSlotIDs.RightHand);
            var left = inventory.GetMatchingEquipmentSlot(EquipmentSlot.EquipmentSlotIDs.LeftHand);
            var main = right ? right.VisualSlot as MainHandVisualSlot : null;
            var offSlot = left ? left.VisualSlot as LeftHandVisualSlot : null;
            if (!main || !offSlot) return;

            var leftSocket = offSlot.transform;
            var twoHandSocket = main.SheathedTwoHandTrans;
            var anchor = leftSocket.parent;
            // The book and sheathed polearm attach to the same accessory bone.
            // The humanoid hand itself remains under the animator's control.
            if ((book || poleaxe) && anchor && anchor.name == "hand_SwordLeft" &&
                leftSocket.name == "HandBowSlot" && twoHandSocket && twoHandSocket.parent == anchor &&
                anchor.parent == animator.GetBoneTransform(HumanBodyBones.LeftHand))
            {
                bool bookAttached = book && (settled || player.Sheathing || leftHandInventory || rightHandInventory) &&
                    IsAttached(left, offHand, leftSocket);
                bool poleaxeAttached = sheathed && poleaxe && IsAttached(right, weapon, twoHandSocket);
                if (bookAttached)
                {
                    RestoreLocal(anchor, HandPosition, HandRotation);
                    RestoreLocal(leftSocket, Vector3.zero, Quaternion.Euler(0f, 186f, 90f));
                    RestoreLocal(offSlot.CurrentVisualTrans, Vector3.zero, Quaternion.identity);
                    if (settled && animator.GetInteger(OffHandType) != -1) player.LeftHandChanged();
                }
                bool transferring = poleaxe && UpdatePoleaxeTransfer(main, right, weapon);
                if (poleaxe && settled && !sheathed && !transferring)
                    RestoreLocal(anchor, HandPosition, HandRotation);
                if (poleaxeAttached && settled && !transferring)
                {
                    if (state.PoleaxeRecoveryStart < 0f) state.PoleaxeRecoveryStart = Time.time;
                    float blend = Mathf.SmoothStep(0f, 1f, (Time.time - state.PoleaxeRecoveryStart) / PoleaxeRecoverySeconds);
                    anchor.localPosition = Vector3.Lerp(anchor.localPosition, HandPosition, blend);
                    anchor.localRotation = Quaternion.Slerp(anchor.localRotation, HandRotation, blend);
                    RestoreLocal(twoHandSocket, new Vector3(0f, -.001f, .007f), Quaternion.Euler(335.54f, 180f, 270f));
                    if (settledLongEnough && animator.GetInteger(WeaponType) != (int)weapon.Type) player.WeaponChanged();
                }
            }

            // Right-hand inventory animations already move the humanoid hand.
            // Give the stock sword its grip as soon as the model is visible.
            if (sword && !sheathed && rightHandInventory && main.transform.name == "HandSlot" &&
                IsAttached(right, weapon, main.transform))
                RestoreLocal(main.CurrentVisualTrans, Vector3.zero, WeaponRotation);

            var hipSocket = main.SheathedTrans;
            if (settledLongEnough && sheathed && sword && hipSocket && hipSocket.name == "Sheath" &&
                IsAttached(right, weapon, hipSocket))
            {
                var hip = hipSocket.parent;
                if (!hip || hip.name != "sheath_Left" || hip.parent != animator.GetBoneTransform(HumanBodyBones.Hips)) return;
                RestoreLocal(hip, HipPosition, HipRotation);
                RestoreLocal(hipSocket, Vector3.zero, Quaternion.Euler(0f, 0f, 270f));
                RestoreLocal(main.CurrentVisualTrans, Vector3.zero, WeaponRotation);
            }
        }

        private static bool UpdatePoleaxeTransfer(MainHandVisualSlot main, EquipmentSlot slot, Weapon weapon)
        {
            PoleaxeTransfer transfer;
            if (!Transfers.TryGetValue(main, out transfer)) return false;
            if (transfer.Visual != main.CurrentVisual || !transfer.Parent || !IsAttached(slot, weapon, transfer.Parent))
            {
                Transfers.Remove(main);
                return false;
            }

            float progress = Mathf.Clamp01((Time.time - transfer.Start) / PoleaxeTransferSeconds);
            float blend = Mathf.SmoothStep(0f, 1f, progress);
            var model = transfer.Visual.transform;
            model.localPosition = Vector3.Lerp(transfer.Position, Vector3.zero, blend);
            model.localRotation = Quaternion.Slerp(transfer.Rotation, WeaponRotation, blend);
            if (progress >= 1f) Transfers.Remove(main);
            return progress < 1f;
        }

        private static bool IsAttached(EquipmentSlot slot, Equipment equipment, Transform socket)
        {
            var visual = slot.VisualSlot.CurrentVisual;
            return slot.EquippedItem == equipment && visual && equipment.OwnerCharacter == slot.Character &&
                visual == equipment.EquippedVisuals && visual.transform.parent == socket &&
                visual.gameObject.activeInHierarchy && !equipment.IsBeingTaken && !equipment.IsBeingThrown &&
                (!visual.SmoothMove || visual.SmoothMove.MoveDone);
        }

        private static void RestoreLocal(Transform anchor, Vector3 position, Quaternion rotation)
        {
            if ((anchor.localPosition - position).sqrMagnitude > .000001f) anchor.localPosition = position;
            if (Quaternion.Angle(anchor.localRotation, rotation) > .5f) anchor.localRotation = rotation;
        }
    }
}
