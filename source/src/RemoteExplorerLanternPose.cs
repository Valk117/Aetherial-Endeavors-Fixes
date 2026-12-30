using System;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal sealed class RemoteExplorerLanternPose : MonoBehaviour
    {
        private const int ExplorerLanternId = 5100000;
        private Character holder;
        private Item item;
        private ItemLanternVisual lantern;
        private Transform socket;
        private Quaternion original, adjusted;
        private bool adjustedThisPose;

        internal static void Install(string managed, ManualLogSource logger)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.RemoteExplorerLanternPose");
            try
            {
                var mount = AccessTools.DeclaredMethod(typeof(VisualSlot), "PositionVisuals", Type.EmptyTypes);
                var release = AccessTools.DeclaredMethod(typeof(VisualSlot), "PutBackVisuals", Type.EmptyTypes);
                var move = AccessTools.DeclaredMethod(typeof(ItemVisual), "SetTransformParent", new[] { typeof(Transform) });
                if (mount == null || release == null || move == null) throw new MissingMethodException("Explorer Lantern visual attachment");
                harmony.Patch(mount, postfix: new HarmonyMethod(typeof(RemoteExplorerLanternPose), "AfterMount"));
                harmony.Patch(release, prefix: new HarmonyMethod(typeof(RemoteExplorerLanternPose), "BeforeRelease"));
                harmony.Patch(move, prefix: new HarmonyMethod(typeof(RemoteExplorerLanternPose), "BeforeReparent"));
                logger.LogInfo("Remote Explorer Lantern presentation repair ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Remote Explorer Lantern presentation repair could not start. " + error);
            }
        }

        private static void AfterMount(VisualSlot __instance, Item ___m_currentItem)
        {
            if (!___m_currentItem || ___m_currentItem.ItemID != ExplorerLanternId) return;
            var visual = __instance.CurrentVisual as ItemLanternVisual;
            if (!visual || !visual.LanternLight || !visual.LanternLight.transform.IsChildOf(visual.transform)) return;
            var holder = __instance.GetComponentInParent<Character>();
            if (!holder || holder.IsAI || holder.IsLocalPlayer) return;

            var correction = visual.GetComponent<RemoteExplorerLanternPose>();
            if (!correction) correction = visual.gameObject.AddComponent<RemoteExplorerLanternPose>();
            correction.holder = holder;
            correction.item = ___m_currentItem;
            correction.lantern = visual;
            correction.socket = __instance.transform;
            correction.adjustedThisPose = false;
            correction.enabled = true;
        }

        private static void BeforeRelease(VisualSlot __instance)
        {
            var visual = __instance.CurrentVisual;
            if (visual) BeforeReparent(visual);
        }

        private static void BeforeReparent(ItemVisual __instance)
        {
            if (!(__instance is ItemLanternVisual)) return;
            var correction = __instance.GetComponent<RemoteExplorerLanternPose>();
            if (correction) correction.enabled = false;
        }

        private void LateUpdate()
        {
            if (!holder || !item || !socket || !lantern || transform.parent != socket)
            {
                enabled = false;
                return;
            }
            if (!PhotonNetwork.inRoom || PhotonNetwork.offlineMode || !holder.OwnerPlayerSys || holder.IsLocalPlayer ||
                holder.LeftHandEquipment != item || !holder.InLocomotion || holder.LocomotionCast || holder.Blocking || holder.LanternIKOff ||
                !lantern.LanternLight)
            {
                RestorePose();
                return;
            }

            // The equipment socket is at the grip. Derive the hanging direction from
            // the lamp itself, so the adjustment does not assume a prefab rotation axis.
            Vector3 lampDirection = transform.InverseTransformPoint(lantern.LanternLight.transform.position);
            if (lampDirection.sqrMagnitude < 0.0025f)
            {
                RestorePose();
                return;
            }
            if (!adjustedThisPose || Quaternion.Angle(transform.localRotation, adjusted) > 0.1f)
                original = transform.localRotation;
            Quaternion native = socket.rotation * original;
            Vector3 direction = native * lampDirection.normalized;
            float weight = CorrectionWeight(Vector3.Dot(direction, Vector3.down));
            if (weight <= 0f)
            {
                RestorePose();
                return;
            }

            var upright = Quaternion.FromToRotation(direction, Vector3.down) * native;
            transform.rotation = Quaternion.Slerp(native, upright, weight);
            adjusted = transform.localRotation;
            adjustedThisPose = true;
        }

        internal static float CorrectionWeight(float downAlignment)
        {
            const float startsAt = 0.65f;
            const float fullyCorrectedAt = 0.25f;
            return Mathf.Clamp01((startsAt - downAlignment) / (startsAt - fullyCorrectedAt));
        }

        private void OnDisable() { RestorePose(); }

        private void RestorePose()
        {
            if (adjustedThisPose && socket && transform.parent == socket && Quaternion.Angle(transform.localRotation, adjusted) <= 0.1f)
                transform.localRotation = original;
            adjustedThisPose = false;
        }
    }
}
