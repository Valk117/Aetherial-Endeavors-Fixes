using System;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class HomingProjectileTargetFix
    {
        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.HomingProjectileTarget");
            try
            {
                var shoot = AccessTools.DeclaredMethod(typeof(RaycastProjectile), "Shoot", new[] {
                    typeof(Vector3), typeof(Vector3), typeof(Vector3), typeof(float), typeof(Character), typeof(string)
                });
                if (shoot == null) throw new MissingMethodException(typeof(RaycastProjectile).FullName, "Shoot");
                harmony.Patch(shoot, prefix: new HarmonyMethod(typeof(HomingProjectileTargetFix), "ValidateTargets"));
                log.LogInfo("Homing projectile launch target repair ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Homing projectile launch target repair could not start. " + error);
            }
        }

        static void ValidateTargets(RaycastProjectile __instance, ref string __5)
        {
            if (!__instance.Homing || __instance.MultiTarget || string.IsNullOrEmpty(__5)) return;
            var characters = CharacterManager.Instance;
            var target = characters ? characters.GetCharacter(__5) : null;
            // Use the native targetless launch when a queued cast outlives its target's scene.
            if (!target || !target.LockingPoint) __5 = string.Empty;
        }
    }
}
