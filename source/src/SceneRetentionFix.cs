using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    // These resources are created for one native owner but live outside its
    // normal destruction hierarchy. No global sweep or forced GC is required.
    internal static class SceneRetentionFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.SceneRetention";
        static readonly FieldInfo StateOwner = AccessTools.Field(typeof(AIState), "m_characterAI");
        internal static void Install(string managed, ManualLogSource log)
        {
            var harmony = new Harmony(Owner); harmony.UnpatchSelf();
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) throw new InvalidOperationException("Unsupported native game build.");
                if (StateOwner == null || StateOwner.FieldType != typeof(CharacterAI)) throw new InvalidOperationException("AI ownership field changed.");
                harmony.Patch(AccessTools.Method(typeof(AISCombatMelee), "Init", new[] { typeof(CharacterAI) }),
                    transpiler: new HarmonyMethod(typeof(SceneRetentionFix), "TrackNativeFactories"));
                harmony.Patch(AccessTools.Method(typeof(CharacterAI), "OnDestroy"),
                    prefix: new HarmonyMethod(typeof(SceneRetentionFix), "ReleaseDestroyedAI"));
                harmony.Patch(AccessTools.Method(typeof(MapMarkerSimpleDisplay), "AppliedPos"),
                    postfix: new HarmonyMethod(typeof(SceneRetentionFix), "TrackMapLabel"));
                harmony.Patch(AccessTools.Method(typeof(MapDisplay), "Clear"),
                    prefix: new HarmonyMethod(typeof(SceneRetentionFix), "ReleaseStaticLabels"));
                log.LogInfo("Scene resource lifetime repairs ready: release owned AI positioning instances and detached map labels when their owners are destroyed.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Scene resource lifetime repairs inactive; original behavior retained. " + ex);
            }
        }
        static IEnumerable<CodeInstruction> TrackNativeFactories(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var field = AccessTools.Field(typeof(AISCombatMelee), "m_positioningModule");
            var stores = code.Select((c, i) => new { c, i }).Where(x => x.c.opcode == OpCodes.Stfld && Equals(x.c.operand, field)).Select(x => x.i).ToArray();
            if (field == null || field.FieldType != typeof(AIPositioning) || stores.Length != 2 ||
                !code[stores[0] - 1].Calls(AccessTools.GetDeclaredMethods(typeof(ScriptableObject)).Single(m => m.Name == "CreateInstance" && m.IsGenericMethodDefinition).MakeGenericMethod(typeof(AIPositioning))) ||
                code[stores[1] - 1].opcode != OpCodes.Isinst || !Equals(code[stores[1] - 1].operand, typeof(AIPositioning)) ||
                !code[stores[1] - 2].Calls(AccessTools.Method(typeof(ScriptableObject), "CreateInstance", new[] { typeof(Type) })))
                throw new InvalidOperationException("Native positioning factory layout changed.");
            foreach (int index in stores.Reverse())
                code.InsertRange(index + 1, new[] {
                    new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldarg_0),
                    new CodeInstruction(OpCodes.Ldfld, field),
                    new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SceneRetentionFix), "OwnPositioning")) });
            return code;
        }
        static void OwnPositioning(AISCombatMelee state, AIPositioning instance)
        {
            if (!state || !instance || instance == state.PositioningModule) return;
            var owner = (CharacterAI)StateOwner.GetValue(state);
            if (!owner) return;
            var lifetime = owner.GetComponents<OwnedAIPositioning>().FirstOrDefault(x => ReferenceEquals(x.Owner, owner));
            if (!lifetime) { lifetime = owner.gameObject.AddComponent<OwnedAIPositioning>(); lifetime.Owner = owner; }
            lifetime.Bind(state.GetInstanceID(), instance);
        }
        static void ReleaseDestroyedAI(CharacterAI __instance)
        {
            if (!__instance) return;
            foreach (var lifetime in __instance.GetComponents<OwnedAIPositioning>())
                if (ReferenceEquals(lifetime.Owner, __instance)) lifetime.Release();
        }
        static void TrackMapLabel(MapMarkerSimpleDisplay __instance)
        {
            if (!__instance || !__instance.SeperateHolder || !__instance.TextHolder || !MapDisplay.Instance) return;
            var label = __instance.SeperateHolder;
            if (label.parent != MapDisplay.Instance.MarkerTextHolder || __instance.TextHolder.transform.parent != label || label == __instance.transform || label.name != __instance.name) return;
            var lifetime = __instance.GetComponent<OwnedMapMarkerLabel>();
            if (!lifetime) lifetime = __instance.gameObject.AddComponent<OwnedMapMarkerLabel>();
            lifetime.Bind(label);
        }
        static void ReleaseStaticLabels(List<MapMarkerSimpleDisplay> ___m_staticMarkers)
        {
            // Clear destroys the static marker hierarchy. Disabled player-added
            // markers belong to a separate native pool and must survive it.
            foreach (var marker in ___m_staticMarkers)
            {
                if (!marker) continue;
                var lifetime = marker.GetComponent<OwnedMapMarkerLabel>();
                if (lifetime) lifetime.Release();
            }
        }
    }

    internal sealed class OwnedAIPositioning : MonoBehaviour
    {
        readonly Dictionary<int, AIPositioning> instances = new Dictionary<int, AIPositioning>();
        internal CharacterAI Owner;
        internal void Bind(int stateID, AIPositioning value)
        {
            AIPositioning old;
            if (instances.TryGetValue(stateID, out old) && old && old != value) UnityEngine.Object.Destroy(old);
            instances[stateID] = value;
        }
        internal void Release()
        {
            foreach (var owned in instances.Values) if (owned) UnityEngine.Object.Destroy(owned);
            instances.Clear(); Owner = null;
        }
        void OnDestroy() { Release(); }
    }

    internal sealed class OwnedMapMarkerLabel : MonoBehaviour
    {
        RectTransform holder;
        internal void Bind(RectTransform value)
        {
            if (holder && holder != value) UnityEngine.Object.Destroy(holder.gameObject);
            holder = value;
        }
        // Disabled/pooled markers retain their labels for reuse.
        void OnDestroy()
        {
            Release();
        }
        internal void Release()
        {
            var owned = holder; holder = null;
            if (owned) UnityEngine.Object.Destroy(owned.gameObject);
        }
    }
}
