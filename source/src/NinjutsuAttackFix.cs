using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class NinjutsuAttackFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.NinjutsuAttack";
        static Type templateType, transformType, blastType;
        static ManualLogSource log;
        static bool warned;
        static object Get(object value, string name) { return value.GetType().GetField(name).GetValue(value); }
        static void Set(object value, string name, object data) { value.GetType().GetField(name).SetValue(value, data); }
        static void EnumValue(object value, string name, string data) { var f = value.GetType().GetField(name); f.SetValue(value, Enum.Parse(f.FieldType, data)); }
        static object Copy(object value) { return typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(value, null); }
        static Array ArrayOf(Type element, params object[] values) { var a = Array.CreateInstance(element, values.Length); for (int i = 0; i < values.Length; i++) a.SetValue(values[i], i); return a; }
        static object[] Values(object value, string name) { return ((IEnumerable)Get(value, name)).Cast<object>().ToArray(); }
        static string Hash(string path) { using (var f = File.OpenRead(path)) using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant(); }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            var h = new Harmony(Owner); h.UnpatchSelf(); log = logger;
            try
            {
                string xml = Path.Combine(plugins, "IggyTheMad-TrainersOfAurai/SideLoader/Items/-2141_Ninjutsu/Ninjutsu.xml");
                if (!File.Exists(xml)) return;
                if (!DonorSceneFixes.SupportedGame(managed) || Hash(xml) != "0bb36fdfff69753c95f3f0f92ebb50090b9fbf88544ec3d4add99c068e5334f1") throw new InvalidOperationException("Unsupported Ninjutsu definition or game.");
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null || Hash(side.Location) != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052") throw new InvalidOperationException("Unsupported SideLoader build.");
                var toa = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "TrainersOfAurai");
                if (toa == null || Hash(toa.Location) != "aecfd8b2e133b35023a0960bf3226337e43d8562a73a05ac3769730c483670de") throw new InvalidOperationException("Unsupported Trainers of Aurai build.");
                templateType = side.GetType("SideLoader.SL_LevelAttackSkill", true);
                transformType = side.GetType("SideLoader.SL_EffectTransform", true);
                blastType = side.GetType("SideLoader.SL_ShootBlast", true);
                h.Patch(AccessTools.DeclaredMethod(side.GetType("SideLoader.SL_Item", true), "OnLateApply"), prefix: new HarmonyMethod(typeof(NinjutsuAttackFix), "BeforeApply"));
                h.Patch(AccessTools.DeclaredMethod(typeof(Blast), "PerformHit"), prefix: new HarmonyMethod(typeof(NinjutsuAttackFix), "BeforeBlastHits"));
                log.LogInfo("Ninjutsu attack repair ready: Chidori contact and Fireball impact effects.");
            }
            catch (Exception ex) { h.UnpatchSelf(); log.LogWarning("Ninjutsu attack repair inactive; original effects retained. " + ex); }
        }
        static void BeforeBlastHits(Blast __instance, List<Hitbox> __0, ref int __1)
        {
            var skill = __instance.SourceSynchronizer as LevelAttackSkill;
            var shot = __instance.ParentEffect as ShootBlast;
            if (skill && skill.ItemID == -2141 && shot && shot.name == "Hit" && __instance.Radius == 8f && __instance.MaxHitTargetCount == 10 && __0 != null)
                __1 = Math.Min(__1, __0.Count);
        }
        static object Transform(string name, object effect)
        {
            object t = Activator.CreateInstance(transformType); Set(t, "TransformName", name);
            Set(t, "Effects", ArrayOf(t.GetType().GetField("Effects").FieldType.GetElementType(), effect)); return t;
        }
        static object DamageBlast(object damage, float radius, Vector3 offset)
        {
            object b = Activator.CreateInstance(blastType);
            EnumValue(b, "BaseBlast", "HiddenBonusDamageBlast_Trap");
            EnumValue(b, "CastPosition", "Local"); Set(b, "LocalPositionAdd", offset); Set(b, "NoAim", true);
            EnumValue(b, "TargetType", "Enemies"); Set(b, "TransformName", "AEFNinjutsuContact");
            Set(b, "SyncType", Get(damage, "SyncType")); EnumValue(b, "OverrideCategory", "None");
            Set(b, "Radius", radius); Set(b, "RefreshTime", -1f); Set(b, "BlastLifespan", 0f); Set(b, "InstantiatedAmount", 1);
            Set(b, "MaxHitTargetCount", -1); Set(b, "AffectHitTargetCenter", true); Set(b, "HitOnShoot", true); Set(b, "IgnoreShooter", true); Set(b, "IgnoreStop", true);
            Set(b, "DontPlayHitSound", true); Set(b, "DelayFirstShoot", -1f);
            EnumValue(damage, "OverrideCategory", "Normal");
            Set(b, "BlastEffects", ArrayOf(transformType, Transform("NormalAEFNinjutsuDamage", damage))); return b;
        }
        // Build and validate the complete replacement graph before assigning it.
        // SideLoader performs its ordinary registration and native synchronization.
        internal static bool TryRepair(object template)
        {
            if (template == null || template.GetType() != templateType || (int)Get(template, "New_ItemID") != -2141 || (int)Get(template, "Target_ItemID") != 8205422) return false;
            var all = Values(template, "EffectTransforms");
            var ten = all.Single(t => (string)Get(t, "TransformName") == "NormalCast1_Chidori");
            var fire = all.Single(t => (string)Get(t, "TransformName") == "NormalCast5_Fireball");
            var hit = Values(ten, "Effects"); var shooters = Values(fire, "Effects");
            if (hit.Length == 1 && hit[0].GetType() == blastType) return false;
            if (hit.Length != 1 || hit[0].GetType().FullName != "SideLoader.SL_PunctualDamage" || Get(hit[0], "OverrideCategory").ToString() != "Hit" || shooters.Length != 1 || shooters[0].GetType().FullName != "SideLoader.SL_ShootProjectile") throw new InvalidOperationException("Unexpected Ninjutsu attack graph.");
            var projTransforms = Values(shooters[0], "ProjectileEffects");
            if (projTransforms.Length != 1) throw new InvalidOperationException("Unexpected Fireball transforms.");
            var impact = Values(projTransforms[0], "Effects");
            if (impact.Length != 2 || impact[0].GetType().FullName != "SideLoader.SL_PunctualDamageAoE" || impact[1].GetType() != blastType || (float)Get(impact[0], "Radius") != 10f || (float)Get(impact[1], "Radius") != 8f) throw new InvalidOperationException("Unexpected Fireball impact graph.");
            var burnTransforms = Values(impact[1], "BlastEffects");
            if (burnTransforms.Length != 1) throw new InvalidOperationException("Unexpected Fireball status transforms.");
            var burning = Values(burnTransforms[0], "Effects");
            if (burning.Length != 1 || burning[0].GetType().FullName != "SideLoader.SL_AddStatusEffect" || (string)Get(burning[0], "StatusEffect") != "Burning" || Get(burning[0], "OverrideCategory").ToString() != "Hit") throw new InvalidOperationException("Unexpected Fireball status effect.");
            var condition = Values(fire, "EffectConditions");
            if (condition.Length != 1 || condition[0].GetType().FullName != "SideLoader.SL_HasStatusLevelCondition" || (int)Get(condition[0], "CompareLevel") != 5) throw new InvalidOperationException("Unexpected Mudra stage condition.");
            var leap = ResourcesPrefabManager.Instance.GetItemPrefab(8100020);
            var nativeLeap = leap.GetComponentsInChildren<ShootBlast>(true).Single();
            if (!nativeLeap.BaseBlast || nativeLeap.BaseBlast.Radius != 3f || nativeLeap.LocalCastPositionAdd != new Vector3(0f, 1f, 1f)) throw new InvalidOperationException("Native leap contact geometry changed.");
            var fixedTen = Copy(ten); var stage = Copy(condition[0]); Set(stage, "CompareLevel", 1);
            Set(fixedTen, "EffectConditions", ArrayOf(fixedTen.GetType().GetField("EffectConditions").FieldType.GetElementType(), stage));
            Set(fixedTen, "Effects", ArrayOf(fixedTen.GetType().GetField("Effects").FieldType.GetElementType(), DamageBlast(Copy(hit[0]), nativeLeap.BaseBlast.Radius, nativeLeap.LocalCastPositionAdd)));
            var fixedFire = Copy(fire); var fixedShooter = Copy(shooters[0]); var fixedImpact = Copy(projTransforms[0]);
            // AoE cannot execute with the null victim of a terrain impact. A native
            // blast supplies real enemy victims, retaining the authored 10m radius.
            var damageType = templateType.Assembly.GetType("SideLoader.SL_PunctualDamage", true); var damage = Activator.CreateInstance(damageType);
            foreach (var f in damageType.GetFields(BindingFlags.Public | BindingFlags.Instance)) f.SetValue(damage, impact[0].GetType().GetField(f.Name).GetValue(impact[0]));
            var damageBlast = DamageBlast(damage, (float)Get(impact[0], "Radius"), Vector3.zero);
            var burnBlast = Copy(impact[1]); var fixedBurnTransform = Copy(burnTransforms[0]); var burn = Copy(burning[0]); EnumValue(burn, "OverrideCategory", "Normal"); Set(burn, "AffectController", false);
            Set(fixedBurnTransform, "Effects", ArrayOf(fixedBurnTransform.GetType().GetField("Effects").FieldType.GetElementType(), burn));
            Set(burnBlast, "BlastEffects", ArrayOf(transformType, fixedBurnTransform)); Set(burnBlast, "HitOnShoot", true); Set(burnBlast, "RefreshTime", -1f); Set(burnBlast, "DelayFirstShoot", -1f); Set(burnBlast, "IgnoreShooter", true); EnumValue(burnBlast, "TargetType", "Enemies");
            Set(fixedImpact, "Effects", ArrayOf(fixedImpact.GetType().GetField("Effects").FieldType.GetElementType(), damageBlast, burnBlast));
            Set(fixedShooter, "ProjectileEffects", ArrayOf(transformType, fixedImpact));
            Set(fixedFire, "Effects", ArrayOf(fixedFire.GetType().GetField("Effects").FieldType.GetElementType(), fixedShooter));
            var replacement = all.Select(t => ReferenceEquals(t, ten) ? fixedTen : ReferenceEquals(t, fire) ? fixedFire : t).ToArray();
            Set(template, "EffectTransforms", ArrayOf(transformType, replacement)); return true;
        }
        static void BeforeApply(object __instance)
        {
            try { if (TryRepair(__instance)) log.LogInfo("Ninjutsu: restored Chidori contact and Fireball damage/burning dispatch."); }
            catch (Exception ex) { if (!warned) { warned = true; log.LogWarning("Ninjutsu attack graph differs from the verified template; no effects changed. " + ex); } }
        }
    }
}
