using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class GrenadeImpactLaunchFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.GrenadeImpactLaunch";
        const string SupportedMod = "12fba2517b3fcc1fb631900d00ffbc2fcada042d36376e9d40e54c7807278308";
        const float MaximumFlightSeconds = 60f;
        static readonly ConditionalWeakTable<Projectile, object> ImpactGrenades = new ConditionalWeakTable<Projectile, object>();
        static readonly object ImpactMarker = new object();
        static FieldInfo remainingLifetime;
        static Action<Projectile> endLife;

        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony(Owner);
            try
            {
                var assembly = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a =>
                    a.GetName().Name == "GrenadeExplodeOnImpact" && File.Exists(a.Location));
                if (assembly == null) return;
                string hash;
                using (var file = File.OpenRead(assembly.Location)) using (var sha = SHA256.Create())
                    hash = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
                if (hash != SupportedMod) return;

                var launch = AccessTools.DeclaredMethod(typeof(ShootProjectile), "PerformShootProjectile",
                    new[] { typeof(Character), typeof(Vector3), typeof(Vector3), typeof(float), typeof(string) });
                var lastShot = AccessTools.DeclaredField(typeof(ShootProjectile), "m_lastShotProjectile");
                var explode = AccessTools.DeclaredMethod(typeof(Projectile), "Explode",
                    new[] { typeof(Collider), typeof(Vector3), typeof(Vector3), typeof(bool) });
                var end = AccessTools.DeclaredMethod(typeof(Projectile), "EndLife", Type.EmptyTypes);
                remainingLifetime = AccessTools.DeclaredField(typeof(Projectile), "m_currentLifespan");
                if (launch == null || lastShot == null || lastShot.FieldType != typeof(Projectile) || explode == null || end == null ||
                    remainingLifetime == null || remainingLifetime.FieldType != typeof(float))
                    throw new InvalidOperationException("Grenade projectile launch layout changed.");
                endLife = (Action<Projectile>)Delegate.CreateDelegate(typeof(Action<Projectile>), end);
                harmony.Patch(explode, prefix: new HarmonyMethod(typeof(GrenadeImpactLaunchFix), "SkipAirburst"));
                harmony.Patch(launch, postfix: new HarmonyMethod(typeof(GrenadeImpactLaunchFix), "ArmGrenade"));
                log.LogInfo("Grenade Explode on Impact launch compatibility ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Grenade Explode on Impact launch compatibility could not start. " + error);
            }
        }

        static void ArmGrenade(ShootProjectile __instance, Projectile ___m_lastShotProjectile)
        {
            var grenade = ___m_lastShotProjectile as PhysicProjectile;
            if (!grenade) return;
            var item = __instance.GetComponentInParent<Throwable>();
            if (!item) return;
            int id = item.ItemID;
            bool baseGrenade = id >= 4600000 && id <= 4600080 && id % 10 == 0;
            if (!baseGrenade && id != -37069) return; // Alchemist's Holy Hand Grenade.

            // Projectile.LateShoot marks it flying later. Set the impact flag here so it is
            // ready before the first collision, including when a sigil changes the projectile.
            grenade.OnlyExplodeOnLayers = false;
            remainingLifetime.SetValue(grenade, Mathf.Max(grenade.Lifespan, MaximumFlightSeconds));
            object marker;
            if (!ImpactGrenades.TryGetValue(grenade, out marker)) ImpactGrenades.Add(grenade, ImpactMarker);
        }

        static bool SkipAirburst(Projectile __instance, Collider __0, SoundPlayer ___m_shootSound, SoundPlayer ___m_travelSound)
        {
            object marker;
            if (__0 || !ImpactGrenades.TryGetValue(__instance, out marker)) return true;
            if (___m_shootSound) ___m_shootSound.Stop(false);
            if (___m_travelSound) ___m_travelSound.Stop(false);
            endLife(__instance);
            return false;
        }
    }
}
