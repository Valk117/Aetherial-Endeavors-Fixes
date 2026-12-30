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
                h.Patch(AccessTools.DeclaredMethod(typeof(StatusEffectManager), "AddStatusEffect",
                    new[] { typeof(StatusEffect), typeof(Character), typeof(string[]) }),
                    prefix: new HarmonyMethod(typeof(WindBulletFix), "BeforeReapply"));
            }
            catch (Exception ex)
            {
                h.UnpatchSelf();
                log.LogWarning("Wind Sigil gun repair unavailable: " + ex.Message);
            }
        }

        // Between expiry and the manager's next cleanup, a level effect can still
        // be registered with zero stacks. AddStack then reads stack[0] and aborts
        // projectile cleanup, allowing the same hit to be processed again.
        static void BeforeReapply(StatusEffectManager __instance, StatusEffect __0, string[] __2)
        {
            if (__2 != null || !(__0 is LevelStatusEffect) || !__0) return;
            string id = __0.IdentifierName;
            if (id != "WindSigil" && id != "Spell Fatigue") return;
            var old = __instance.GetStatusEffectOfName(id) as LevelStatusEffect;
            if (old && old != __0 && old.HasEnded && old.StackCount == 0 &&
                old.EffectFamily != null && __0.EffectFamily != null &&
                (string)old.EffectFamily == (string)__0.EffectFamily)
                __instance.RemoveStatusWithIdentifierName(id);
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
            var spellHit = hits.Single(t => t.TransformName == "HitEffectsSpell");
            var magic = spellHit.EffectConditions.OfType<SL_HasStatusEffectEffectCondition>().Single();
            if (!magic.CheckOwner || magic.Invert || magic.SelectorValue != loaded.Replace("Loaded", "Spell") ||
                magic.StatusSelectorType != StatusEffectSelectorTypes.StatusSpecific ||
                !ResourcesPrefabManager.Instance.GetStatusEffectPrefab(magic.SelectorValue))
                throw new InvalidOperationException("Missing Spell Bullet selector for " + loaded);

            // Keep animation, ammo consumption and sound exactly once, outside the projectile choices.
            var common = Copy(source);
            common.Effects = source.Effects.Where(e => e != shot).ToArray();
            output.Add(common);
            var notLoaded = Copy(ordinary);
            notLoaded.Invert = true;
            var notSpell = Copy(magic);
            notSpell.Invert = true;
            var bolt = hits.Single(t => t.TransformName == "HitEffectsBolt");
            var normalSP = hits.Single(t => t.TransformName == "HitEffectsLoadedSP");
            var magicSP = hits.Single(t => t.TransformName == "HitEffectsSpellSP");
            var other = Copy(shot);
            other.ProjectileEffects = hits.Where(x => x != hit && x != normalSP && x != spellHit && x != magicSP).ToArray();
            output.Add(Branch(source, "Special", other, notLoaded, notSpell));

            bool aura = ResourcesPrefabManager.Instance.GetStatusEffectPrefab("WindSigil");
            bool anchor = ResourcesPrefabManager.Instance.GetStatusEffectPrefab("MiniSigilWind");
            AddRound(source, output, shot, "Regular", hit, normalSP, bolt, aura, anchor, ordinary);

            var spell = Copy(shot);
            spell.ProjectileEffects = new[] { spellHit, magicSP, bolt };
            if (ResourcesPrefabManager.Instance.GetStatusEffectPrefab("QuickDraw"))
            {
                // A spell round obtained without Quick-Draw still uses its original hit.
                output.Add(Branch(source, "SpellOther", spell, notLoaded, magic, Status("QuickDraw", true)));
                AddRound(source, output, shot, "Quick", spellHit, magicSP, bolt, aura, anchor,
                    notLoaded, magic, Status("QuickDraw", false));
            }
            else output.Add(Branch(source, "SpellOther", spell, notLoaded, magic));
        }

        static SL_HasStatusEffectEffectCondition Status(string name, bool invert)
        {
            return new SL_HasStatusEffectEffectCondition {
                SelectorValue = name, StatusSelectorType = StatusEffectSelectorTypes.StatusSpecific,
                CheckOwner = true, Invert = invert
            };
        }

        static void AddRound(SL_EffectTransform source, List<SL_EffectTransform> output,
            SL_ShootProjectile shot, string name, SL_EffectTransform hit, SL_EffectTransform bound,
            SL_EffectTransform bolt, bool aura, bool anchor, params SL_EffectCondition[] ammo)
        {
            var plain = Copy(shot);
            plain.ProjectileEffects = new[] { hit, bound, bolt };
            var lightning = Copy(shot);
            lightning.BaseProjectile = SL_ShootProjectile.ProjectilePrefabs.BulletLightning;
            var electricHit = Copy(hit);
            var original = hit.Effects.OfType<SL_WeaponDamage>().Single();
            var damage = Copy(original);
            damage.OverrideType = DamageType.Types.Electric;
            // Scale the selected round. Quick-Draw keeps its 0.4 base, fatigue and refund rolls.
            damage.Damage_Multiplier *= 1.6f;
            damage.Impact_Multiplier *= 1.6f;
            electricHit.Effects = hit.Effects.Select(e => e == original ? damage : e).ToArray();
            lightning.ProjectileEffects = new[] { electricHit, bound, bolt };

            // Mutually exclusive at the time of firing. The anchor covers the caster
            // between aura pulses. WindSigil covers allies inside the mobile circle.
            var remaining = new List<SL_EffectCondition>(ammo);
            if (anchor)
            {
                output.Add(Branch(source, name + "Anchor", lightning,
                    remaining.Concat(new[] { Status("MiniSigilWind", false) }).ToArray()));
                remaining.Add(Status("MiniSigilWind", true));
            }
            if (aura)
            {
                output.Add(Branch(source, name + "Aura", lightning,
                    remaining.Concat(new[] { Status("WindSigil", false) }).ToArray()));
                remaining.Add(Status("WindSigil", true));
            }
            output.Add(Branch(source, name + "Inside", lightning,
                remaining.Concat(new[] { InWind(false) }).ToArray()));
            output.Add(Branch(source, name + "Outside", plain,
                remaining.Concat(new[] { InWind(true) }).ToArray()));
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
                    (off ? "off-hand pistols." : "main-hand handguns and muskets.") +
                    " Mobile anchor=" + (bool)ResourcesPrefabManager.Instance.GetStatusEffectPrefab("MiniSigilWind") +
                    ", mobile aura=" + (bool)ResourcesPrefabManager.Instance.GetStatusEffectPrefab("WindSigil") +
                    ", Quick-Draw=" + (bool)ResourcesPrefabManager.Instance.GetStatusEffectPrefab("QuickDraw") + ".");
            }
            catch (Exception ex)
            {
                log.LogWarning("Keeping original Shoot n Load " + skill.New_ItemID + ": " + ex.Message);
            }
        }
    }
}
