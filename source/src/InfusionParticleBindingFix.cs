using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class InfusionParticleBindingFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.InfusionParticleBinding";
        static ManualLogSource log;
        static bool warned;
        static readonly ConditionalWeakTable<ParticleSystem, object> BladeShapes = new ConditionalWeakTable<ParticleSystem, object>();
        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        internal static void Install(string managed, ManualLogSource logger)
        {
            log = logger;
            var harmony = new Harmony(Owner);
            harmony.UnpatchSelf();
            try
            {
                var assembly = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader_ExtendedEffects");
                if (assembly == null) return;
                if (Hash(assembly.Location) != "0f72d4dc45abac91f3d3a4b865c1e359a382d556341ccf91bd6c65bcf2d264a4" ||
                    Hash(Path.Combine(managed, "Assembly-CSharp.dll")) != "01acb2e4bf1026868f021233bbd923f50a4d971e24582412879cca955f7adfa7")
                    throw new InvalidOperationException("Unrecognized Extended Effects or game assembly.");
                var original = AccessTools.Method(typeof(ItemVisual), "AddImbueFX", new[] { typeof(ImbueStack), typeof(Weapon) });
                var foreign = AccessTools.Method(assembly.GetType("SideLoader_ExtendedEffects.Patches.ItemVisualPatches+ItemVisualAddImbueVFXPatch", true), "Prefix");
                var patches = Harmony.GetPatchInfo(original);
                if (patches == null || !patches.Prefixes.Any(p => p.PatchMethod == foreign))
                    throw new InvalidOperationException("Expected Extended Effects infusion patch is not registered.");
                // Run after the existing attachment routine. Its pooling,
                // ownership, stack registration and dual-weapon setup stay native.
                harmony.Patch(original, postfix: new HarmonyMethod(typeof(InfusionParticleBindingFix), "AfterAttach") { priority = Priority.Last });
                log.LogInfo("Infusion particle binding compatibility ready: weapon bodies and reused effects retain the correct emitter.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Infusion particle binding compatibility inactive; original visuals retained. " + ex);
            }
        }
        static bool Eligible(Renderer renderer, Weapon weapon)
        {
            if (!renderer || !renderer.gameObject.activeInHierarchy || renderer.GetComponent<WeaponTrail>() || renderer.name.Contains("LeftHand")) return false;
            var visual = renderer.GetComponentInParent<ItemVisual>();
            return visual && visual.IsLinkedToItem(weapon);
        }
        static Renderer Body(ItemVisual visual, Weapon weapon)
        {
            // A rigid weapon may have a small animated cloth decoration. Match
            // native body selection before falling back to a genuinely skinned model.
            MeshRenderer mesh = null;
            foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (Eligible(renderer, weapon) && filter && filter.sharedMesh) mesh = renderer;
            }
            if (mesh) return mesh;
            SkinnedMeshRenderer skin = null;
            foreach (var renderer in visual.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (Eligible(renderer, weapon) && renderer.sharedMesh) skin = renderer;
            return skin;
        }
        static MeshRenderer KnivesMasterBody(ItemVisual visual, int itemId)
        {
            string prefab;
            switch (itemId)
            {
                case -23054:
                case -23055:
                    prefab = "fangdagger";
                    break;
                case -23056:
                case -23057:
                    prefab = "savagedagger";
                    break;
                default:
                    return null;
            }

            // SideLoader attaches the replacement mesh under the equipment visual.
            // The replacement models use a mesh Unity cannot sample for emission.
            foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || renderer.GetComponent<WeaponTrail>()) continue;
                string name = renderer.name;
                if (name != prefab && name != prefab + "(Clone)" &&
                    name != prefab + "_sv" && name != prefab + "_sv(Clone)") continue;
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter && filter.sharedMesh) return renderer;
            }
            return null;
        }
        static Transform SourceTransform(Transform target, Transform instanceRoot, Transform sourceRoot)
        {
            if (target == instanceRoot) return sourceRoot;
            if (!target || !target.parent) return null;
            var parent = SourceTransform(target.parent, instanceRoot, sourceRoot);
            int index = target.GetSiblingIndex();
            if (!parent || index >= parent.childCount) return null;
            var source = parent.GetChild(index);
            return source.name == target.name ? source : null;
        }
        static void Bind(Transform instance, Transform source, Renderer body, MeshFilter knife = null)
        {
            if (!instance || !source) return;
            foreach (var particle in instance.GetComponentsInChildren<ParticleSystem>(true))
            {
                var sourceTransform = SourceTransform(particle.transform, instance, source);
                var template = sourceTransform ? sourceTransform.GetComponent<ParticleSystem>() : null;
                if (!template) continue;
                var authored = template.shape;
                var shape = particle.shape;
                bool meshEmitter = authored.shapeType == ParticleSystemShapeType.MeshRenderer || authored.shapeType == ParticleSystemShapeType.SkinnedMeshRenderer;
                if (meshEmitter && knife && !knife.sharedMesh.isReadable)
                {
                    BindBladeShape(particle, knife);
                    continue;
                }
                bool hadBladeShape = BladeShapes.Remove(particle);
                if (!body && !hadBladeShape) continue;
                var wanted = meshEmitter ? (body is SkinnedMeshRenderer ? ParticleSystemShapeType.SkinnedMeshRenderer : ParticleSystemShapeType.MeshRenderer) : authored.shapeType;
                bool changed = hadBladeShape || shape.shapeType != wanted ||
                    (meshEmitter && (wanted == ParticleSystemShapeType.MeshRenderer ? (Renderer)shape.meshRenderer : shape.skinnedMeshRenderer) != body);
                if (!changed) continue;
                bool playing = particle.isPlaying;
                particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                shape.meshRenderer = null;
                shape.skinnedMeshRenderer = null;
                shape.shapeType = wanted;
                if (hadBladeShape)
                {
                    shape.position = authored.position;
                    shape.rotation = authored.rotation;
                    shape.scale = authored.scale;
                }
                if (meshEmitter && body)
                {
                    if (body is MeshRenderer) shape.meshRenderer = (MeshRenderer)body;
                    else shape.skinnedMeshRenderer = (SkinnedMeshRenderer)body;
                }
                // Extended Effects only changes shape category and renderer.
                // Keep authored non-mesh shapes and all emission/material settings.
                if (playing) particle.Play(false);
            }
        }
        static void BindBladeShape(ParticleSystem particle, MeshFilter knife)
        {
            var meshTransform = knife.transform;
            var particleTransform = particle.transform;
            var bounds = knife.sharedMesh.bounds;
            // Use a slender volume along the replacement blade's local Y axis.
            // Convert to emitter space to account for the fire prefab's local offsets.
            var dimensions = Vector3.Scale(bounds.size, new Vector3(.28f, .8f, .55f));
            var center = particleTransform.InverseTransformPoint(meshTransform.TransformPoint(bounds.center));
            var rotation = (Quaternion.Inverse(particleTransform.rotation) * meshTransform.rotation).eulerAngles;
            var scale = new Vector3(
                particleTransform.InverseTransformVector(meshTransform.TransformVector(Vector3.right * dimensions.x)).magnitude,
                particleTransform.InverseTransformVector(meshTransform.TransformVector(Vector3.up * dimensions.y)).magnitude,
                particleTransform.InverseTransformVector(meshTransform.TransformVector(Vector3.forward * dimensions.z)).magnitude);

            var shape = particle.shape;
            bool playing = particle.isPlaying;
            particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            shape.meshRenderer = null;
            shape.skinnedMeshRenderer = null;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = center;
            shape.rotation = rotation;
            shape.scale = scale;
            BladeShapes.GetValue(particle, _ => new object());
            if (playing) particle.Play(false);
        }
        static void AfterAttach(ItemVisual __instance, ImbueStack __0, Weapon __1)
        {
            try
            {
                if (!__instance || __0 == null || !__1 || !__0.ImbuedEffectPrefab || !__0.ImbueFX) return;
                var source = __0.ImbuedEffectPrefab.ImbueFX;
                var knife = KnivesMasterBody(__instance, __1.ItemID);
                var body = knife ? knife : Body(__instance, __1);
                Bind(__0.ImbueFX, source, body, knife ? knife.GetComponent<MeshFilter>() : null);
                if (__1 is DualMeleeWeapon && __0.FXDuplicate)
                {
                    // The game already made and parented the second-hand copy.
                    var parent = __0.FXDuplicate.parent;
                    var left = parent ? parent.GetComponent<MeshRenderer>() : null;
                    if (left) Bind(__0.FXDuplicate, source, left);
                }
            }
            catch (Exception ex)
            {
                if (!warned) { warned = true; log.LogWarning("Could not rebind an infusion visual. " + ex); }
            }
        }
    }
}
