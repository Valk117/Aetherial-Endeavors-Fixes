using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class PolearmGuardGripFix
    {
        private const int GiantkindPoleaxe = -40016;
        private const int GoldLichStaff = -40020;
        private const float GuardReleaseSeconds = 0.32f;
        private const float GripReleaseStart = 0.20f;

        private static readonly ConditionalWeakTable<ItemVisual, Transform> GuardGrips =
            new ConditionalWeakTable<ItemVisual, Transform>();
        private static readonly Quaternion HalberdGripRotation = Quaternion.Euler(58.1f, 205.7f, 26.8f);
        private static readonly ConditionalWeakTable<Character, GuardRelease> GuardReleases =
            new ConditionalWeakTable<Character, GuardRelease>();

        private sealed class GuardRelease
        {
            internal Weapon Weapon;
            internal float ReleasedAt = -1f;
            internal Vector3 RightHandPosition;
            internal Quaternion RightHandRotation;
            internal bool HasGuardPose;
        }

        internal static void Install(string managed, ManualLogSource logger)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.PolearmGuardGrip");
            try
            {
                var method = AccessTools.DeclaredMethod(typeof(IKControl), "LeftHandIK", Type.EmptyTypes);
                harmony.Patch(method,
                    prefix: new HarmonyMethod(typeof(PolearmGuardGripFix), "TrackGuardRelease"),
                    postfix: new HarmonyMethod(typeof(PolearmGuardGripFix), "BlendGuardRelease"),
                    transpiler: new HarmonyMethod(typeof(PolearmGuardGripFix), "UseGuardGrip"));
                logger.LogInfo("Giantkind Poleaxe guard grip and Gold-Lich Staff drawn grip correction ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Polearm guard grip correction could not start. " + error);
            }
        }

        private static void TrackGuardRelease(Character ___m_character)
        {
            if (!___m_character) return;
            var weapon = ___m_character.CurrentWeapon;
            if (!weapon || weapon.ItemID != GiantkindPoleaxe || ___m_character.Sheathed || ___m_character.Sheathing ||
                ___m_character.IsCasting || ___m_character.Dodging || !___m_character.Alive)
            {
                GuardReleases.Remove(___m_character);
                return;
            }

            if (___m_character.Blocking)
            {
                var guard = GuardReleases.GetOrCreateValue(___m_character);
                if (guard.Weapon != weapon || guard.ReleasedAt >= 0f) guard.HasGuardPose = false;
                guard.Weapon = weapon;
                guard.ReleasedAt = -1f;
            }
            else
            {
                GuardRelease guard;
                if (!GuardReleases.TryGetValue(___m_character, out guard)) return;
                if (guard.Weapon != weapon || !guard.HasGuardPose ||
                    (guard.ReleasedAt >= 0f && Time.time - guard.ReleasedAt > GuardReleaseSeconds))
                    GuardReleases.Remove(___m_character);
                else if (guard.ReleasedAt < 0f)
                    guard.ReleasedAt = Time.time;
            }
        }

        private static void BlendGuardRelease(Character ___m_character, Animator ___m_animator,
            ref float ___m_leftHandWeight, ref float ___m_leftHandRotWeight)
        {
            GuardRelease guard;
            if (!___m_character || !___m_animator || !GuardReleases.TryGetValue(___m_character, out guard)) return;
            var target = ResolveGrip(guard.Weapon);
            var rightHand = ___m_animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (!target || !rightHand || !target.IsChildOf(rightHand)) return;
            var characterRoot = ___m_character.transform;
            if (guard.ReleasedAt < 0f)
            {
                guard.RightHandPosition = characterRoot.InverseTransformPoint(rightHand.position);
                guard.RightHandRotation = Quaternion.Inverse(characterRoot.rotation) * rightHand.rotation;
                guard.HasGuardPose = true;
                return;
            }

            // Ease the weapon hand out of guard. The support hand follows the
            // same transform so it stays on the shaft as the weapon comes down.
            float elapsed = Time.time - guard.ReleasedAt;
            float follow = Mathf.SmoothStep(0f, 1f, elapsed / GripReleaseStart);
            float weight = 1f - Mathf.SmoothStep(0f, 1f, (elapsed - GripReleaseStart) / (GuardReleaseSeconds - GripReleaseStart));
            Vector3 position = Vector3.Lerp(characterRoot.TransformPoint(guard.RightHandPosition), rightHand.position, follow);
            Quaternion rotation = Quaternion.Slerp(characterRoot.rotation * guard.RightHandRotation, rightHand.rotation, follow);
            Quaternion turn = rotation * Quaternion.Inverse(rightHand.rotation);
            // Humanoid IK goal axes and origins differ from the model's wrist bone.
            Vector3 goalPosition = ___m_animator.GetIKPosition(AvatarIKGoal.RightHand);
            Quaternion goalRotation = ___m_animator.GetIKRotation(AvatarIKGoal.RightHand);
            ___m_animator.SetIKPosition(AvatarIKGoal.RightHand, position + turn * (goalPosition - rightHand.position));
            ___m_animator.SetIKRotation(AvatarIKGoal.RightHand, turn * goalRotation);
            ___m_animator.SetIKPositionWeight(AvatarIKGoal.RightHand, weight);
            ___m_animator.SetIKRotationWeight(AvatarIKGoal.RightHand, weight);
            ___m_animator.SetIKPosition(AvatarIKGoal.LeftHand, position + turn * (target.position - rightHand.position));
            ___m_animator.SetIKRotation(AvatarIKGoal.LeftHand, turn * target.rotation);
            ___m_leftHandWeight = Mathf.Min(___m_leftHandWeight, weight);
            ___m_leftHandRotWeight = Mathf.Min(___m_leftHandRotWeight, weight);
            ___m_animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, ___m_leftHandWeight);
            ___m_animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, ___m_leftHandRotWeight);
        }

        private static IEnumerable<CodeInstruction> UseGuardGrip(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var getter = AccessTools.PropertyGetter(typeof(Weapon), "OffHandTrans");
            var resolver = AccessTools.DeclaredMethod(typeof(PolearmGuardGripFix), "ResolveGrip");
            var lookups = code.Where(instruction => instruction.Calls(getter)).ToArray();
            if (lookups.Length != 5) throw new InvalidOperationException("Unexpected two-handed grip lookups.");
            foreach (var lookup in lookups)
            {
                lookup.opcode = OpCodes.Call;
                lookup.operand = resolver;
            }
            return code;
        }

        private static Transform ResolveGrip(Weapon weapon)
        {
            int itemId = weapon.ItemID;
            if (itemId != GiantkindPoleaxe && itemId != GoldLichStaff) return weapon.OffHandTrans;
            var character = weapon.OwnerCharacter;
            var visual = weapon.EquippedVisuals;
            GuardRelease release;
            if (!character || character.Sheathed || character.Sheathing || character.CurrentWeapon != weapon ||
                (itemId == GiantkindPoleaxe && !GuardReleases.TryGetValue(character, out release)) ||
                !weapon.TwoHandedRight || !visual || visual.ItemID != itemId || !visual.gameObject.activeInHierarchy)
                return weapon.OffHandTrans;

            Transform grip;
            if (GuardGrips.TryGetValue(visual, out grip) && grip) return grip;
            GuardGrips.Remove(visual);
            grip = new GameObject("AetherialGuardGrip").transform;
            grip.SetParent(visual.transform, false);
            // Match the vanilla halberd's wrist clearance relative to each model's shaft.
            if (itemId == GiantkindPoleaxe)
            {
                grip.localPosition = new Vector3(-0.6753f, 0.130f, -0.025f);
                var shaftAxis = new Vector3(-0.9970f, 0.0698f, -0.0348f);
                grip.localRotation = Quaternion.FromToRotation(Vector3.left, shaftAxis) * HalberdGripRotation;
            }
            else
            {
                grip.localPosition = new Vector3(-0.6753f, 0.106f, -0.0235f);
                grip.localRotation = HalberdGripRotation;
            }
            GuardGrips.Add(visual, grip);
            return grip;
        }
    }
}
