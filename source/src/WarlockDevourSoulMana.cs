using System;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class WarlockDevourSoulMana
    {
        const int DevourSoulId = 12347654;
        const float MaximumRefund = 20f;

        sealed class PaidCast
        {
            internal Character Caster;
            internal float Spent;
            internal bool Refunded;
        }

        static readonly ConditionalWeakTable<Skill, PaidCast> pendingCasts = new ConditionalWeakTable<Skill, PaidCast>();
        [ThreadStatic] static PaidCast activeBlast;

        internal static void Install(string managedDirectory, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managedDirectory)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.DevourSoulMana");
            try
            {
                harmony.Patch(AccessTools.DeclaredMethod(typeof(Skill), "ConsumeResources"),
                    prefix: Hook("BeforePayment"), postfix: Hook("AfterPayment"));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(Item), "CastInterrupted"), prefix: Hook("ClearInterruptedCast"));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(ShootBlast), "ActivateLocally"),
                    prefix: Hook("BeforeBlast"), finalizer: Hook("AfterBlast"));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(WeaponDamage), "DealHit", new[] { typeof(Character) }),
                    prefix: Hook("BeforeHit"), postfix: Hook("AfterHit"));
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Could not install Warlock's Devour Soul Frayed killing-blow mana reward. " + error);
            }
        }

        static HarmonyMethod Hook(string name) { return new HarmonyMethod(typeof(WarlockDevourSoulMana), name); }

        static void BeforePayment(Skill __instance, out float __state)
        {
            __state = float.NaN;
            if (__instance.ItemID != DevourSoulId) return;
            pendingCasts.Remove(__instance);
            var caster = __instance.OwnerCharacter;
            if (caster && caster.IsLocalPlayer) __state = caster.Stats.CurrentMana;
        }

        static void AfterPayment(Skill __instance, float __state)
        {
            if (float.IsNaN(__state)) return;
            var caster = __instance.OwnerCharacter;
            if (!caster) return;
            float spent = __state - caster.Stats.CurrentMana;
            if (spent > 0f)
                pendingCasts.Add(__instance, new PaidCast { Caster = caster, Spent = spent });
        }

        static void ClearInterruptedCast(Item __instance)
        {
            var skill = __instance as Skill;
            if (skill && skill.ItemID == DevourSoulId) pendingCasts.Remove(skill);
        }

        static void BeforeBlast(ShootBlast __instance, out PaidCast __state)
        {
            __state = activeBlast;
            activeBlast = null;
            var skill = __instance.SourceSynchronizer as Skill;
            PaidCast paid;
            if (!skill || skill.ItemID != DevourSoulId || !pendingCasts.TryGetValue(skill, out paid)) return;
            // Devour Soul launches one immediate blast. A miss also uses up this cast's refund eligibility.
            pendingCasts.Remove(skill);
            if (paid.Caster == __instance.SourceCharacter) activeBlast = paid;
        }

        static void AfterBlast(PaidCast __state) { activeBlast = __state; }

        static void BeforeHit(WeaponDamage __instance, Character __0, out PaidCast __state)
        {
            __state = null;
            var paid = activeBlast;
            if (paid == null || paid.Refunded || !paid.Caster || paid.Caster != __instance.SourceCharacter ||
                !__0 || __0 == paid.Caster || !__0.Alive || __0.IsUndyingDead) return;
            switch (__instance.name)
            {
                case "AEF_DevourSoulFrayedNormal":
                case "AEF_DevourSoulAuraNormal":
                    if (__0.StatusEffectMngr && __0.StatusEffectMngr.GetStatusEffectOfName("Frayed") != null)
                        __state = paid;
                    break;
            }
        }

        static void AfterHit(Character __0, PaidCast __state, DamageList __result)
        {
            if (__state == null || __state.Refunded || !__state.Caster || !__0 || __0.Stats.CurrentHealth > 0f ||
                __result == null || !(__result.TotalDamage > 0f)) return;
            __state.Refunded = true;
            __state.Caster.Stats.RestaureMana(null, Math.Min(MaximumRefund, __state.Spent * .5f));
        }
    }
}
