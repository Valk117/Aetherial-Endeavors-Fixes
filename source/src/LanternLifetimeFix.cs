using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class LanternLifetimeFix
    {
        static FieldInfo ownerField;
        static ManualLogSource log;
        static bool reported;

        internal static void Install(string managed, ManualLogSource logger)
        {
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed))
                {
                    logger.LogWarning("Lantern lifetime fix inactive: game assembly differs from the tested build.");
                    return;
                }
                Type iterator = typeof(ItemLanternVisual).GetNestedType("<DelayedLight>d__18", BindingFlags.NonPublic);
                MethodInfo moveNext = iterator == null ? null : iterator.GetMethod("MoveNext", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                FieldInfo owner = iterator == null ? null : iterator.GetField("<>4__this", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (moveNext == null || moveNext.ReturnType != typeof(bool) || moveNext.GetParameters().Length != 0 || owner == null || owner.FieldType != typeof(ItemLanternVisual))
                    throw new InvalidOperationException("The expected lantern coroutine was not found.");
                ownerField = owner;
                log = logger;
                new Harmony("Outwardz.AetherialEndeavorsFixes.LanternLifetime").Patch(moveNext,
                    prefix: new HarmonyMethod(typeof(LanternLifetimeFix).GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic)));
                logger.LogInfo("Lantern lifetime fix ready.");
            }
            catch (Exception ex)
            {
                logger.LogWarning("Lantern lifetime fix could not start; other fixes remain active. " + ex);
            }
        }

        // Unity keeps a managed wrapper after its native object is destroyed.
        // End only orphaned coroutines; live lanterns execute the original body.
        static bool Prefix(object __instance, ref bool __result)
        {
            var owner = (ItemLanternVisual)ownerField.GetValue(__instance);
            if (owner) return true;
            __result = false;
            if (!reported && log != null)
            {
                reported = true;
                log.LogInfo("Stopped a delayed lantern effect after its scene object was destroyed.");
            }
            return false;
        }
    }
}
