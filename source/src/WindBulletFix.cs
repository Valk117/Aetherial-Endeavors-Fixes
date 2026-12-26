using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using SideLoader;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    // Only installed after AnimationEventCopyFix checks the game, SideLoader and both
    // Classfixes Shoot n Load definitions. No changes to files or shared projectiles.
    internal static class WindBulletFix
    {
        const int WindSigil = 8000050;
        const string Prefix = "NormalAEFWind";
        static ManualLogSource log;
        static readonly MethodInfo CloneMethod = typeof(object).GetMethod("MemberwiseClone",
            BindingFlags.NonPublic | BindingFlags.Instance);

        internal static void Install(ManualLogSource logger)
        {
            log = logger;
            var h = new Harmony("Outwardz.AetherialEndeavorsFixes.WindBullet");
            try
            {
                h.UnpatchSelf();
                h.Patch(AccessTools.DeclaredMethod(typeof(SL_Item), "OnLateApply"),
                    prefix: new HarmonyMethod(typeof(WindBulletFix), "BeforeApply"));
                h.Patch(AccessTools.DeclaredMethod(typeof(Projectile), "Shoot"),
                    prefix: new HarmonyMethod(typeof(WindBulletFix), "WindTrail"));
                h.Patch(AccessTools.DeclaredMethod(typeof(VFXSystem), "Play"),
                    prefix: new HarmonyMethod(typeof(WindBulletFix), "ChargedStart"));
            }
            catch (Exception ex)
            {
                h.UnpatchSelf();
                log.LogWarning("Wind Sigil gun repair unavailable: " + ex.Message);
            }
        }

        // The skill loads Wind Bullet with a returning shatter projectile.
        // Its flakes have no weapon mesh. Leave vanilla Shatter Bullet alone.
        static void WindTrail(Projectile __instance)
        {
            var source = __instance.SourceSynchronizer as Skill;
            if (!source || source.ItemID != -35016 ||
                !__instance.name.StartsWith("BulletShatter(Clone)", StringComparison.Ordinal)) return;
            var flakes = __instance.transform.Find("ProjectileFX/flakes (1)");
            var emitter = flakes ? flakes.GetComponent<ParticleSystem>() : null;
            if (!emitter || emitter.GetComponent<VFXParticlesOnRenderer>()) return;
            var shape = emitter.shape;
            if (!shape.enabled || shape.shapeType != ParticleSystemShapeType.MeshRenderer ||
                shape.meshShapeType != ParticleSystemMeshShapeType.Triangle || shape.meshRenderer) return;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .025f;
        }

        // On first use, activation can emit before VFXPlayed binds the body.
        // Resolve the same surface one step earlier and retain normal renderer updates.
        static void ChargedStart(VFXSystem __instance, Character __0)
        {
            if (!__0 || !__instance.name.StartsWith("HexDoomVFX(Clone)", StringComparison.Ordinal)) return;
            var parent = __instance.transform.parent;
            var skill = parent ? parent.GetComponent<Skill>() : null;
            if (!skill || skill.ItemID != -23277 || !__0.Visuals) return;
            var binder = __instance.GetComponent<VFXParticlesOnChar>();
            var particles = __instance.GetComponent<ParticleSystem>();
            if (!binder || binder.Type != VFXParticlesOnChar.CharRendererType.Body || !particles) return;
            var body = __0.Visuals.ActiveVisualsBody;
            if (!body || !body.Renderer || !body.Renderer.sharedMesh) return;
            var shape = particles.shape;
            if (!shape.enabled || shape.meshShapeType != ParticleSystemMeshShapeType.Triangle ||
                (shape.shapeType != ParticleSystemShapeType.SkinnedMeshRenderer &&
                 shape.shapeType != ParticleSystemShapeType.MeshRenderer)) return;
            shape.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer;
            shape.skinnedMeshRenderer = body.Renderer;
        }

        // Copy only the template nodes we edit. SideLoader instantiates separate
        // components, so tuning the lightning hit never mutates any other round.
        static T Copy<T>(T node) where T : class
        {
            return (T)CloneMethod.Invoke(node, null);
        }

        static SL_ProximityCondition InWind(bool invert)
        {
            // Same world item, range and center offset as vanilla Fire/Reload.
            return new SL_ProximityCondition {
                RequiredItems = new List<SL_Skill.SkillItemReq> {
                    new SL_Skill.SkillItemReq { ItemID = WindSigil, Quantity = 1, Consume = false }
                },
                MaxDistance = 2.25f, Offset = new Vector3(0f, -.5f, 0f),
                ProximityAngle = -1f, OrMode = false, Invert = invert
            };
        }

        static SL_EffectTransform Branch(SL_EffectTransform original, string name,
            SL_ShootProjectile shot, params SL_EffectCondition[] extra)
        {
            var branch = Copy(original);
            branch.TransformName = Prefix + original.TransformName + name;
            branch.Effects = new SL_Effect[] { shot };
            branch.EffectConditions = original.EffectConditions.Concat(extra).ToArray();
            return branch;
        }

        static void Split(SL_EffectTransform source, string loaded, List<SL_EffectTransform> output)
        {
            var shot = source.Effects.OfType<SL_ShootProjectile>().Single();
            if (shot.BaseProjectile != SL_ShootProjectile.ProjectilePrefabs.BulletNormal ||
                shot.EffectBehaviour != EditBehaviours.Destroy ||
                (source.ChildEffects != null && source.ChildEffects.Length != 0))
                throw new InvalidOperationException("Unexpected projectile template.");

            var hits = shot.ProjectileEffects;
            var hit = hits.Single(t => t.TransformName == "HitEffectsLoaded");
            var ordinary = hit.EffectConditions.OfType<SL_HasStatusEffectEffectCondition>().Single();
            if (!ordinary.CheckOwner || ordinary.Invert || ordinary.SelectorValue != loaded ||
                ordinary.StatusSelectorType != StatusEffectSelectorTypes.StatusSpecific ||
                !ResourcesPrefabManager.Instance.GetStatusEffectPrefab(loaded))
                throw new InvalidOperationException("Missing ordinary round selector for " + loaded);
            var special = Copy(ordinary);
            special.Invert = true;

            // Leave consumption, animation and audio on their original trigger.
            // All three firing choices keep the same hand, gun tag and ammo family checks.
            var common = Copy(source);
            common.Effects = source.Effects.Where(e => e != shot).ToArray();
            output.Add(common);
            output.Add(Branch(source, "Special", shot, special));

            var plain = Copy(shot);
            var spellbound = hits.Single(t => t.TransformName == "HitEffectsLoadedSP");
            var bolt = hits.Single(t => t.TransformName == "HitEffectsBolt");
            plain.ProjectileEffects = new[] { hit, spellbound, bolt };
            output.Add(Branch(source, "Outside", plain, ordinary, InWind(true)));

            var lightning = Copy(shot);
            lightning.BaseProjectile = SL_ShootProjectile.ProjectilePrefabs.BulletLightning;
            var electricHit = Copy(hit);
            var damage = Copy((SL_WeaponDamage)hit.Effects.Single());
            damage.OverrideType = DamageType.Types.Electric;
            damage.Damage_Multiplier = 1.6f;
            damage.Impact_Multiplier = 1.6f;
            electricHit.Effects = new SL_Effect[] { damage };
            lightning.ProjectileEffects = new[] { electricHit, spellbound, bolt };
            output.Add(Branch(source, "Inside", lightning, ordinary, InWind(false)));
        }

        static void BeforeApply(SL_Item __instance)
        {
            var skill = __instance as SL_MeleeSkill;
            if (skill == null || (skill.New_ItemID != -35110 && skill.New_ItemID != -35111) ||
                !string.Equals(skill.SLPackName, "classfixesmas", StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                if (skill.EffectTransforms.Any(t => t.TransformName.StartsWith(Prefix, StringComparison.Ordinal))) return;
                if (skill.Target_ItemID != 8100120 || skill.EffectBehaviour != EditBehaviours.Destroy ||
                    !ResourcesPrefabManager.Instance.GetItemPrefab(WindSigil) ||
                    !SL_ShootProjectile.GetProjectilePrefab(SL_ShootProjectile.ProjectilePrefabs.BulletLightning))
                    throw new InvalidOperationException("Unsupported skill or missing vanilla assets.");

                bool off = skill.New_ItemID == -35110;
                var expected = new HashSet<string>(off ? new[] { "NormalEffectsPistolShotSolo" } :
                    new[] { "NormalEffectsHandgunShotSolo", "NormalEffectsMusketShot" });
                var result = new List<SL_EffectTransform>();
                foreach (var group in skill.EffectTransforms)
                {
                    if (expected.Remove(group.TransformName))
                        Split(group, off ? "Loaded Bullet" : "Loaded Bullet Handgun", result);
                    else result.Add(group);
                }
                if (expected.Count != 0) throw new InvalidOperationException("Unexpected shot groups.");
                skill.EffectTransforms = result.ToArray();
                log.LogInfo("Wind Sigil Lightning Bullet enabled for " +
                    (off ? "off-hand pistols." : "main-hand handguns and muskets."));
            }
            catch (Exception ex)
            {
                log.LogWarning("Keeping original Shoot n Load " + skill.New_ItemID + ": " + ex.Message);
            }
        }
    }
}