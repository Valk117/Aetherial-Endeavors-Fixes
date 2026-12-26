using System;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class DevourSoulDamageLabelFix
    {
        sealed class Hit
        {
            internal Character Target;
            internal DamageList Damage;
        }

        [ThreadStatic] static Hit current;

        internal static void Install(Type damageLabels, Harmony harmony)
        {
            var resolved = new HarmonyMethod(typeof(DevourSoulDamageLabelFix), "SaveHitDamage") { priority = Priority.First };
            harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponDamage), "DealHit", new[] { typeof(Character) }),
                prefix: new HarmonyMethod(typeof(DevourSoulDamageLabelFix), "StartHit"),
                postfix: resolved,
                finalizer: new HarmonyMethod(typeof(DevourSoulDamageLabelFix), "EndHit"));
            harmony.Patch(AccessTools.DeclaredMethod(damageLabels, "AddDamageLabel"),
                prefix: new HarmonyMethod(typeof(DevourSoulDamageLabelFix), "UseResolvedDamage"));
        }

        static void StartHit(WeaponDamage __instance, Character __0, out Hit __state)
        {
            __state = current;
            current = null;
            if (!__0 || !__0.Alive) return;
            switch (__instance.name)
            {
                case "AEF_DevourSoulBaseNormal":
                case "AEF_DevourSoulFrayedNormal":
                case "AEF_DevourSoulAuraNormal":
                    current = new Hit { Target = __0 };
                    break;
            }
        }

        static void SaveHitDamage(Character __0, DamageList __result)
        {
            if (current != null && current.Target == __0)
                current.Damage = __result;
        }

        static void UseResolvedDamage(ref DamageList __0, Character __2)
        {
            // Use the resolved hit for every Devour Soul label. Combat HUD recalculates with post-hit stats.
            if (current != null && current.Target == __2 && current.Damage != null)
                __0 = current.Damage;
        }

        static void EndHit(Hit __state) { current = __state; }
    }
}
