using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class MinimapSceneLifetimeFix
    {
        static EventInfo gameplayResumed;
        static MethodInfo onSceneLoaded;

        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            LocalCoopOwnership.InstallPlugin("com.sinai.outward.minimap",
                "52c66fb91deb2ac34e7bf22ce493fc45662263b4396ca0fa96374511994a566d", Install, log);
        }

        static void Install(Assembly assembly, Harmony harmony)
        {
            var script = assembly.GetType("Minimap.MinimapScript", true);
            var loader = AccessTools.TypeByName("SideLoader.SL");
            gameplayResumed = loader == null ? null : loader.GetEvent("OnGameplayResumedAfterLoading",
                BindingFlags.Public | BindingFlags.Static);
            onSceneLoaded = AccessTools.DeclaredMethod(script, "SL_OnSceneLoaded", Type.EmptyTypes);
            if (gameplayResumed == null || onSceneLoaded == null || onSceneLoaded.ReturnType != typeof(void))
                throw new InvalidOperationException("Minimap scene hook changed.");
            var init = AccessTools.DeclaredMethod(script, "Init", new[] { typeof(Character) });
            harmony.Patch(init, prefix: new HarmonyMethod(typeof(MinimapSceneLifetimeFix), "Attach"));
            harmony.Patch(onSceneLoaded, prefix: new HarmonyMethod(typeof(MinimapSceneLifetimeFix), "MapStillExists"));
        }

        static void Attach(MonoBehaviour __instance)
        {
            foreach (var lifetime in __instance.GetComponents<MinimapSubscription>())
                if (ReferenceEquals(lifetime.Owner, __instance)) return;
            __instance.gameObject.AddComponent<MinimapSubscription>().Owner = __instance;
        }

        static bool MapStillExists(MonoBehaviour __instance)
        {
            if (__instance) return true;
            Unsubscribe(__instance);
            return false;
        }

        internal static void Unsubscribe(MonoBehaviour map)
        {
            if (ReferenceEquals(map, null)) return;
            var handler = Delegate.CreateDelegate(gameplayResumed.EventHandlerType, map, onSceneLoaded);
            gameplayResumed.RemoveEventHandler(null, handler);
        }
    }

    internal sealed class MinimapSubscription : MonoBehaviour
    {
        internal MonoBehaviour Owner;

        void OnDestroy()
        {
            MinimapSceneLifetimeFix.Unsubscribe(Owner);
            Owner = null;
        }
    }
}
