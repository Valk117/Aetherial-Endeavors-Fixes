using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace AetherialEndeavorsFixes
{
    internal static class LocalCoopOverlays
    {
        const int LabelsPerPlayer = 32;
        const string FrostBullet = "Tchernobill.CombatHUDPatch";
        static FieldInfo hudCanvas;
        static FieldInfo damageLabels;
        static FieldInfo damageLabelRect;
        static FieldInfo targetSplit;
        static FieldInfo timerViews;
        static FieldInfo timerRect;
        static FieldInfo statusPanels;
        static FieldInfo statusTimersEnabled;
        static FieldInfo statusIcons;
        static FieldInfo iconImage;
        static FieldInfo targetPlayer;
        static FieldInfo targetHealth;
        static FieldInfo attributeCanvas;
        static Func<Camera, bool> isInterior;
        static FieldInfo lumenEnabled;

        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            bool combatHud = LocalCoopOwnership.InstallPlugin("com.sinai.combathud",
                "665339c04d07a4f8da1ea659c184e63ac03830e93a3cd8a1fc4d910c2d6e7448", InstallCombatHud, log);
            if (combatHud)
                LocalCoopOwnership.InstallPlugin(FrostBullet,
                    "eddc7a8264a933a4b8e5003298d111db76691ed9325da42dd53ac6756fc4f068",
                    InstallFrostBullet, log);
            LocalCoopOwnership.InstallPlugin("iggy.customattributes",
                "a2e36ed474727985a8ac05037a5d2924879ea5c37112cbc2b8a569e33454cc48", InstallAttributeText, log);
            LocalCoopOwnership.InstallPlugin("com.argon.outward.ue5overhaul",
                "bdb5e85bd11002cc4721031f1e24cf2ed1b576553cbab6a17ef9cd66dfe16c30", InstallLumen, log);
        }

        static HarmonyMethod Hook(string name) { return new HarmonyMethod(typeof(LocalCoopOverlays), name); }

        static void InstallCombatHud(Assembly assembly, Harmony harmony)
        {
            var plugin = assembly.GetType("CombatHUD.CombatHUD", true);
            var damage = assembly.GetType("CombatHUD.DamageLabels", true);
            var players = assembly.GetType("CombatHUD.PlayersManager", true);
            var targets = assembly.GetType("CombatHUD.TargetManager", true);
            hudCanvas = AccessTools.DeclaredField(plugin, "HUDCanvas");
            damageLabels = AccessTools.DeclaredField(damage, "LabelHolders");
            damageLabelRect = AccessTools.DeclaredField(damageLabels.FieldType.GetGenericArguments()[0], "rectTransform");
            targetSplit = AccessTools.DeclaredField(targets, "SplitID");
            targetPlayer = AccessTools.DeclaredField(targets, "LinkedCharacter");
            targetHealth = AccessTools.DeclaredField(targets, "targetHealthText");
            timerViews = AccessTools.DeclaredField(players, "statusTimerViews");
            statusPanels = AccessTools.DeclaredField(players, "statusPanels");
            statusTimersEnabled = AccessTools.DeclaredField(assembly.GetType("CombatHUD.HUDConfig", true), "Player_StatusTimers");
            statusIcons = AccessTools.DeclaredField(typeof(StatusEffectPanel), "m_statusIcons");
            iconImage = AccessTools.DeclaredField(typeof(StatusEffectIcon), "m_icon");
            timerRect = AccessTools.DeclaredField(timerViews.FieldType.GetGenericArguments()[1].GetGenericArguments()[0], "rectTransform");
            harmony.Patch(AccessTools.DeclaredMethod(plugin, "Setup"), postfix: Hook("TrackHud"));
            harmony.Patch(AccessTools.DeclaredMethod(players, "AddNewView"), postfix: Hook("TrackTimer"));
            var guard = Hook("PreparePlayerTimers");
            guard.priority = Priority.First;
            guard.before = new[] { FrostBullet };
            harmony.Patch(AccessTools.DeclaredMethod(players, "UpdatePlayerStatuses"),
                prefix: guard, postfix: Hook("PlacePlayerTimers"));
            harmony.Patch(AccessTools.DeclaredMethod(damage, "IsScreenPosVisible"), prefix: Hook("UseCameraViewport"));
            harmony.Patch(AccessTools.DeclaredMethod(damage, "UpdatePlayer"), transpiler: Hook("LimitDamageLabels"));
            harmony.Patch(AccessTools.DeclaredMethod(targets, "SetView"), transpiler: Hook("ProjectPosition"));
            harmony.Patch(AccessTools.DeclaredMethod(targets, "UpdateTargetHUD"), postfix: Hook("PlaceTargetHealth"));
            harmony.Patch(AccessTools.DeclaredMethod(targets, "Update"), prefix: Hook("RefreshTargetOwner"));
            DevourSoulDamageLabelFix.Install(damage, harmony);
        }

        static void TrackHud()
        {
            var gameObject = (GameObject)hudCanvas.GetValue(null);
            var root = gameObject ? gameObject.GetComponent<Canvas>() : null;
            if (!root) return;
            var overlay = SecondaryPlayerOverlay.For(root, true);
            var labels = (IList)damageLabels.GetValue(null);
            for (int i = LabelsPerPlayer; i < labels.Count; i++)
                overlay.Track((RectTransform)damageLabelRect.GetValue(labels[i]), true);
            foreach (var manager in root.GetComponentsInChildren(targetSplit.DeclaringType, true))
                if ((int)targetSplit.GetValue(manager) == 1) overlay.Track(manager.transform, false);
        }

        static void TrackTimer(Component __instance, int playerID)
        {
            if (playerID != 1) return;
            var timers = (IList)((IDictionary)timerViews.GetValue(__instance))[playerID];
            var root = ((GameObject)hudCanvas.GetValue(null)).GetComponent<Canvas>();
            SecondaryPlayerOverlay.For(root, true).Track((RectTransform)timerRect.GetValue(timers[timers.Count - 1]), true);
        }

        static void InstallFrostBullet(Assembly assembly, Harmony harmony)
        {
            var type = assembly.GetType("CombatHUDPatch.CombatHUDPatch+PlayersManager_UpdatePlayerStatuses", true);
            harmony.Patch(AccessTools.DeclaredMethod(type, "Prefix"), transpiler: Hook("FindTimerFactoryOnPlayersManager"));
        }

        static IEnumerable<CodeInstruction> FindTimerFactoryOnPlayersManager(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var getType = AccessTools.DeclaredMethod(typeof(Type), "GetType", Type.EmptyTypes);
            var getTypeFromHandle = AccessTools.DeclaredMethod(typeof(Type), "GetTypeFromHandle");
            int matches = 0;
            for (int i = 2; i + 1 < code.Count; i++)
            {
                if (!Equals(code[i - 2].operand, timerViews.DeclaringType) ||
                    !code[i - 1].Calls(getTypeFromHandle) || !code[i].Calls(getType) ||
                    code[i + 1].opcode != OpCodes.Ldstr || !Equals(code[i + 1].operand, "AddNewView")) continue;
                // typeof(PlayersManager) already supplies the owner. GetType would switch it to RuntimeType.
                code[i].opcode = OpCodes.Nop;
                code[i].operand = null;
                matches++;
            }
            if (matches != 1) throw new InvalidOperationException("Frost Bullet timer factory lookup changed.");
            return code;
        }

        static Character PlayerFor(int splitID)
        {
            var split = SplitScreenManager.Instance;
            if (!split || splitID < 0 || splitID >= split.LocalPlayers.Count) return null;
            return split.LocalPlayers[splitID].AssignedCharacter;
        }

        static bool PreparePlayerTimers(Component __instance, int splitID)
        {
            var enabled = (BepInEx.Configuration.ConfigEntry<bool>)statusTimersEnabled.GetValue(null);
            var player = PlayerFor(splitID);
            var ui = player ? player.CharacterUI : null;
            if (enabled.Value && ui)
            {
                var panels = (IDictionary)statusPanels.GetValue(__instance);
                var key = player.UID.Value;
                var panel = panels[key] as StatusEffectPanel;
                if (!panel || !panel.transform.IsChildOf(ui.transform))
                {
                    panel = ui.GetComponentInChildren<StatusEffectPanel>(true);
                    if (panel) panels[key] = panel;
                }
                if (panel) return true;
            }
            var timers = ((IDictionary)timerViews.GetValue(__instance))[splitID] as IList;
            if (timers != null)
                foreach (var timer in timers)
                {
                    var rect = (RectTransform)timerRect.GetValue(timer);
                    if (rect && rect.gameObject.activeSelf) rect.gameObject.SetActive(false);
                }
            return false;
        }

        static void PlacePlayerTimers(Component __instance, int splitID)
        {
            if (splitID != 1 || !SecondaryPlayerOverlay.SecondaryHud()) return;
            var player = PlayerFor(splitID);
            if (!player) return;
            var panel = ((IDictionary)statusPanels.GetValue(__instance))[player.UID.Value] as StatusEffectPanel;
            if (!panel) return;
            var timers = (IList)((IDictionary)timerViews.GetValue(__instance))[splitID];
            var icons = (IDictionary)statusIcons.GetValue(panel);
            int index = 0;
            foreach (StatusEffectIcon icon in icons.Values)
            {
                if (!icon || !icon.gameObject.activeSelf) continue;
                if (index >= timers.Count) break;
                var rect = (RectTransform)timerRect.GetValue(timers[index++]);
                if (!rect || !rect.gameObject.activeSelf) continue;
                var image = (Graphic)iconImage.GetValue(icon);
                if (!image || !image.canvas) continue;
                var source = image.canvas.rootCanvas;
                var point = RectTransformUtility.WorldToScreenPoint(SecondaryPlayerOverlay.CanvasCamera(source), image.rectTransform.position);
                point.y += 25f * source.pixelRect.height / 1080f;
                SetScreenPosition(rect, point);
            }
        }

        static void RefreshTargetOwner(Component __instance)
        {
            var player = PlayerFor((int)targetSplit.GetValue(__instance));
            if (!ReferenceEquals(targetPlayer.GetValue(__instance), player)) targetPlayer.SetValue(__instance, player);
        }

        static void PlaceTargetHealth(Component __instance, Character target)
        {
            if ((int)targetSplit.GetValue(__instance) != 1 || !SecondaryPlayerOverlay.SecondaryHud()) return;
            var player = PlayerFor(1);
            var text = (Text)targetHealth.GetValue(__instance);
            if (!player || !player.CharacterCamera || !text || !text.gameObject.activeSelf) return;
            var camera = player.CharacterCamera.CameraScript;
            if (!camera) return;
            var point = RectTransformUtility.WorldToScreenPoint(camera, target.UIBarPosition);
            point.y += 10f * camera.pixelHeight / 1080f;
            SetScreenPosition(text.rectTransform, point);
        }

        static void SetScreenPosition(Transform view, Vector3 point)
        {
            if (SecondaryPlayerOverlay.SecondaryHud())
            {
                var canvas = view.GetComponentInParent<Canvas>();
                var rect = view.parent as RectTransform;
                if (canvas && rect)
                {
                    var camera = SecondaryPlayerOverlay.CanvasCamera(canvas.rootCanvas);
                    if (camera && RectTransformUtility.ScreenPointToWorldPointInRectangle(rect, point, camera, out point))
                    {
                        view.position = point;
                        return;
                    }
                }
            }
            view.position = point;
        }

        static IEnumerable<CodeInstruction> ProjectPosition(IEnumerable<CodeInstruction> code)
        {
            var setter = AccessTools.PropertySetter(typeof(Transform), "position");
            int matches = 0;
            foreach (var instruction in code)
            {
                if (instruction.Calls(setter))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.DeclaredMethod(typeof(LocalCoopOverlays), "SetScreenPosition");
                    matches++;
                }
                yield return instruction;
            }
            if (matches != 1) throw new InvalidOperationException("Combat HUD projected position changed.");
        }

        static IEnumerable<CodeInstruction> LimitDamageLabels(IEnumerable<CodeInstruction> code)
        {
            var count = AccessTools.PropertyGetter(damageLabels.FieldType, "Count");
            var clamp = AccessTools.DeclaredMethod(typeof(LocalCoopOverlays), "PlayerLabelEnd");
            int replacements = 0;
            foreach (var instruction in ProjectPosition(code))
            {
                yield return instruction;
                if (!instruction.Calls(count)) continue;
                // UpdatePlayer is an instance method; its first explicit argument is the split index.
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return new CodeInstruction(OpCodes.Call, clamp);
                replacements++;
            }
            if (replacements != 1) throw new InvalidOperationException("Combat HUD damage label loop changed.");
        }

        static int PlayerLabelEnd(int count, int splitID)
        {
            return SplitScreenManager.Instance.LocalPlayerCount == 2 ? Math.Min(count, (splitID + 1) * LabelsPerPlayer) : count;
        }

        static void InstallAttributeText(Assembly assembly, Harmony harmony)
        {
            var text = assembly.GetType("CustomAttributes.TextDisplayManager", true);
            attributeCanvas = AccessTools.DeclaredField(text, "Canvas");
            harmony.Patch(AccessTools.DeclaredMethod(text, "BorrowOrCreateTexts"), postfix: Hook("TrackAttributeText"));
            harmony.Patch(AccessTools.DeclaredMethod(text, "IsScreenPosVisible"), prefix: Hook("UseCameraViewport"));
        }

        static void TrackAttributeText(Text[] __result)
        {
            var root = (Canvas)attributeCanvas.GetValue(null);
            if (root && __result.Length > 1 && __result[1])
                SecondaryPlayerOverlay.For(root).Track(__result[1].transform, true);
        }

        static bool UseCameraViewport(ref Vector3 screenPos, int splitID, ref bool __result)
        {
            var split = SplitScreenManager.Instance;
            if (!split || split.LocalPlayerCount != 2) return true;
            var camera = split.LocalPlayers[splitID].CameraScript;
            __result = camera && screenPos.z > 0f && screenPos.x >= 0f && screenPos.x <= 1f &&
                screenPos.y >= 0f && screenPos.y <= 1f;
            if (__result)
            {
                var rect = camera.pixelRect;
                screenPos.x = rect.x + rect.width * screenPos.x;
                screenPos.y = rect.y + rect.height * screenPos.y;
            }
            return false;
        }

        static void InstallLumen(Assembly assembly, Harmony harmony)
        {
            var lumen = assembly.GetType("OutwardUE5Overhaul.Pipeline.LumenGIEngine", true);
            var apply = AccessTools.DeclaredMethod(lumen, "ApplyAtmosphereGI");
            lumenEnabled = AccessTools.DeclaredField(apply.GetParameters()[0].ParameterType, "EnableLumenGI");
            isInterior = (Func<Camera, bool>)Delegate.CreateDelegate(typeof(Func<Camera, bool>),
                AccessTools.DeclaredMethod(lumen, "IsCameraInInterior"));
            harmony.Patch(apply, transpiler: Hook("UseSharedAmbientWhenNeeded"));
        }

        static IEnumerable<CodeInstruction> UseSharedAmbientWhenNeeded(IEnumerable<CodeInstruction> code)
        {
            int replacements = 0;
            foreach (var instruction in code)
            {
                yield return instruction;
                if (!instruction.LoadsField(lumenEnabled)) continue;
                yield return new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(LocalCoopOverlays), "AllowSharedLumen"));
                replacements++;
            }
            if (replacements != 1) throw new InvalidOperationException("UE5 atmosphere setting changed.");
        }

        static bool AllowSharedLumen(bool enabled)
        {
            if (!enabled) return false;
            var split = SplitScreenManager.Instance;
            if (!split || split.LocalPlayerCount != 2) return true;
            var first = split.LocalPlayers[0].CameraScript;
            var second = split.LocalPlayers[1].CameraScript;
            // RenderSettings are shared by both cameras. Reuse the original ambient when they disagree.
            return !first || !second || isInterior(first) == isInterior(second);
        }
    }

    internal sealed class SecondaryPlayerOverlay : MonoBehaviour
    {
        struct Placement
        {
            internal Transform OriginalParent;
            internal bool KeepWorldPosition;
        }

        readonly Dictionary<Transform, Placement> views = new Dictionary<Transform, Placement>();
        Canvas original;
        Canvas secondary;
        Canvas nativeRoot;
        bool followNativeHud;
        int display;

        internal static SecondaryPlayerOverlay For(Canvas root, bool followHud = false)
        {
            var owner = root.GetComponent<SecondaryPlayerOverlay>();
            if (owner) return owner;
            owner = root.gameObject.AddComponent<SecondaryPlayerOverlay>();
            owner.original = root;
            owner.followNativeHud = followHud;
            return owner;
        }

        internal void Track(Transform view, bool keepWorldPosition)
        {
            if (!view || views.ContainsKey(view)) return;
            RefreshDisplay();
            var placement = new Placement { OriginalParent = view.parent, KeepWorldPosition = keepWorldPosition };
            views.Add(view, placement);
            Place(view, placement);
        }

        void LateUpdate() { RefreshDisplay(); }

        internal static bool SecondaryHud()
        {
            var split = SplitScreenManager.Instance;
            return split && split.LocalPlayerCount == 2 && split.LocalPlayers.Count > 1 &&
                split.CurrentSplitType == SplitScreenManager.SplitType.MultiDisplay;
        }

        internal static Camera CanvasCamera(Canvas canvas)
        {
            return canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        }

        static Canvas FindNativeHud(int display)
        {
            var player = SplitScreenManager.Instance.LocalPlayers[1];
            var ui = player.CharUI;
            var nested = ui ? ui.GetComponentInParent<Canvas>() : null;
            var root = nested ? nested.rootCanvas : null;
            var camera = CanvasCamera(root);
            int output = camera ? camera.targetDisplay : root ? root.targetDisplay : 0;
            return output == display ? root : null;
        }

        void RefreshDisplay()
        {
            int next = 0;
            if (SecondaryHud())
            {
                var camera = SplitScreenManager.Instance.LocalPlayers[1].CameraScript;
                if (camera) next = camera.targetDisplay;
            }
            var nextRoot = followNativeHud && next > 0 ? FindNativeHud(next) : null;
            if (!ReferenceEquals(nativeRoot, nextRoot))
            {
                // Restore each view before replacing the previous display container.
                display = 0;
                foreach (var entry in views) Place(entry.Key, entry.Value);
                ReleaseCanvas();
                nativeRoot = nextRoot;
            }
            if (display != next)
            {
                display = next;
                foreach (var entry in views) Place(entry.Key, entry.Value);
            }
            if (secondary) secondary.enabled = display > 0 && original.enabled && original.gameObject.activeInHierarchy;
        }

        void Place(Transform view, Placement placement)
        {
            if (!view || !placement.OriginalParent) return;
            if (display > 0 && !secondary) CreateSecondaryCanvas();
            var parent = display > 0 ? secondary.transform : placement.OriginalParent;
            if (view.parent != parent) view.SetParent(parent, !nativeRoot && placement.KeepWorldPosition);
        }

        void CreateSecondaryCanvas()
        {
            var root = new GameObject(original.name + " - Player 2", typeof(RectTransform));
            DontDestroyOnLoad(root);
            secondary = root.AddComponent<Canvas>();
            secondary.sortingOrder = original.sortingOrder;
            secondary.referencePixelsPerUnit = original.referencePixelsPerUnit;
            var camera = CanvasCamera(nativeRoot);
            secondary.renderMode = camera ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
            secondary.worldCamera = camera;
            if (camera) secondary.planeDistance = nativeRoot.planeDistance;
            secondary.targetDisplay = display;
            var scaler = original.GetComponent<CanvasScaler>();
            if (!scaler) return;
            var copy = root.AddComponent<CanvasScaler>();
            copy.uiScaleMode = scaler.uiScaleMode;
            copy.scaleFactor = scaler.scaleFactor;
            copy.referencePixelsPerUnit = scaler.referencePixelsPerUnit;
            copy.referenceResolution = scaler.referenceResolution;
            copy.screenMatchMode = scaler.screenMatchMode;
            copy.matchWidthOrHeight = scaler.matchWidthOrHeight;
            copy.physicalUnit = scaler.physicalUnit;
            copy.fallbackScreenDPI = scaler.fallbackScreenDPI;
            copy.defaultSpriteDPI = scaler.defaultSpriteDPI;
        }

        void OnDisable() { if (secondary) secondary.enabled = false; }
        void ReleaseCanvas()
        {
            if (secondary) Destroy(secondary.gameObject);
            secondary = null;
        }
        void OnDestroy() { ReleaseCanvas(); }
    }
}
