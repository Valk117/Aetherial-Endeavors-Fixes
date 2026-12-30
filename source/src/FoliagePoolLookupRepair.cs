using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using uNature.Core.Pooling;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class FoliagePoolLookupRepair
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.FoliagePoolLookup";
        static readonly Guid SupportedBuild = new Guid("b490486e-4e30-4f09-a4d3-4194c17394ea");

        internal static void Install(ManualLogSource log)
        {
            if (typeof(Pool).Module.ModuleVersionId != SupportedBuild)
            {
                log.LogWarning("Foliage pool lookup repair skipped for an unsupported game assembly.");
                return;
            }

            var harmony = new Harmony(Owner);
            try
            {
                harmony.Patch(AccessTools.DeclaredMethod(typeof(Pool), "RemoveDuplications", new[] { typeof(string) }),
                    transpiler: new HarmonyMethod(typeof(FoliagePoolLookupRepair), "ReplaceSearch") { priority = Priority.First });
                log.LogInfo("Foliage pool lookup repair ready. Duplicate pools still use the game's cleanup.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Foliage pool lookup repair could not be applied. " + error);
            }
        }

        static IEnumerable<CodeInstruction> ReplaceSearch(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var search = typeof(UnityEngine.Object).GetMethods().Single(method =>
                method.Name == "FindObjectsOfType" && method.IsGenericMethodDefinition && method.GetParameters().Length == 0)
                .MakeGenericMethod(typeof(Pool));
            var call = code.Single(instruction => instruction.Calls(search));
            call.operand = AccessTools.DeclaredMethod(typeof(FoliagePoolLookupRepair), "FindActivePools");
            return code;
        }

        static Pool[] FindActivePools()
        {
            return FindActiveSceneComponents<Pool>().ToArray();
        }

        internal static List<T> FindActiveSceneComponents<T>() where T : Component
        {
            // On the supported Unity build, the resource lookup bypasses the native
            // activity check before type filtering. Check activity only on the requested type.
            var active = new List<T>();
            foreach (var component in Resources.FindObjectsOfTypeAll<T>())
            {
                if (!component || (component.hideFlags & HideFlags.DontSaveInEditor) != 0)
                    continue;

                var gameObject = component.gameObject;
                if (gameObject && (gameObject.hideFlags & HideFlags.DontSaveInEditor) == 0 &&
                    gameObject.scene.IsValid() && gameObject.activeInHierarchy)
                    active.Add(component);
            }

            active.Sort((left, right) => left.GetInstanceID().CompareTo(right.GetInstanceID()));
            return active;
        }
    }
}
