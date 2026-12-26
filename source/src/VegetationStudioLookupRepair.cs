using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    // Unity 2020.3.26f1 can fault inside GameObject::IsActive during the global
    // Object.FindObjectsOfType scan while the next scene is enabling its terrains.
    // Replace the lookup instructions, never the terrain/manager callbacks.
    internal static class VegetationStudioLookupRepair
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.VegetationStudioLookup";
        const string AssemblyName = "AwesomeTechnologies.VegetationStudioPro.Runtime";
        static readonly Guid SupportedBuild = new Guid("15d67714-78df-41f0-ad64-ae9e26fc251c");

        internal static void Install(string managed, ManualLogSource log)
        {
            var h = new Harmony(Owner);
            try
            {
                h.UnpatchSelf();
                if (!DonorSceneFixes.SupportedGame(managed)) return;
                var vegetation = Assembly.Load(AssemblyName);
                if (vegetation.ManifestModule.ModuleVersionId != SupportedBuild)
                    throw new NotSupportedException("Unknown Vegetation Studio build.");

                var manager = vegetation.GetType("AwesomeTechnologies.VegetationStudio.VegetationStudioManager", true);
                Patch(h, manager, "FindInstance", "ReplaceSingle");
                log.LogInfo("Vegetation Studio manager lookup repair ready. Terrain refresh and registration retained.");
            }
            catch (Exception ex)
            {
                h.UnpatchSelf();
                log.LogWarning("Vegetation Studio manager lookup repair unavailable. " + ex.Message);
                return;
            }

            // Other activation paths in the same assembly use the same native
            // search. Keep the manager repair independent of these optional sites.
            var setup = new Harmony(Owner + ".Setup");
            try
            {
                setup.UnpatchSelf();
                var vegetation = Assembly.Load(AssemblyName);
                var system = vegetation.GetType("AwesomeTechnologies.VegetationSystem.VegetationSystemPro", true);
                var wind = vegetation.GetType("AwesomeTechnologies.Grass.WindController", true);
                Patch(setup, wind, "FindWindZone", "ReplaceSingle");
                Patch(setup, system, "FindDirectionalLight", "ReplaceMultiple");
                Patch(setup, system, "AutoSelectCamera", "ReplaceMultiple");
                log.LogInfo("Vegetation Studio wind, sun and camera lookup repairs ready.");
            }
            catch (Exception ex)
            {
                setup.UnpatchSelf();
                log.LogWarning("Vegetation Studio setup lookup repairs unavailable. " + ex.Message);
            }
        }

        static void Patch(Harmony h, Type type, string name, string replacement)
        {
            var method = AccessTools.DeclaredMethod(type, name, Type.EmptyTypes);
            if (method == null) throw new MissingMethodException(type.FullName, name);
            h.Patch(method, transpiler: new HarmonyMethod(typeof(VegetationStudioLookupRepair), replacement)
                { priority = Priority.First });
        }

        static IEnumerable<CodeInstruction> ReplaceSingle(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var search = AccessTools.DeclaredMethod(typeof(UnityEngine.Object), "FindObjectOfType", new[] { typeof(Type) });
            int index = code.FindIndex(i => i.Calls(search));
            if (index < 2 || code.Count(i => i.Calls(search)) != 1 || code[index - 2].opcode != OpCodes.Ldtoken ||
                !code[index - 1].Calls(AccessTools.Method(typeof(Type), "GetTypeFromHandle")))
                throw new InvalidOperationException("Unexpected vegetation single search.");
            Type target = code[index - 2].operand as Type;
            if (target == null || (target.FullName != "AwesomeTechnologies.VegetationStudio.VegetationStudioManager" &&
                target.FullName != "UnityEngine.WindZone")) throw new InvalidOperationException("Unexpected manager or wind type.");
            code[index].operand = AccessTools.DeclaredMethod(typeof(VegetationStudioLookupRepair), "FirstActive")
                .MakeGenericMethod(target);
            return code;
        }

        static IEnumerable<CodeInstruction> ReplaceMultiple(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var search = typeof(UnityEngine.Object).GetMethods().Single(m => m.Name == "FindObjectsOfType" &&
                m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
            var call = code.Single(i => i.Calls(search.MakeGenericMethod(typeof(Light))) ||
                i.Calls(search.MakeGenericMethod(typeof(Camera))));
            var target = ((MethodInfo)call.operand).GetGenericArguments()[0];
            call.operand = AccessTools.DeclaredMethod(typeof(VegetationStudioLookupRepair), "AllActive")
                .MakeGenericMethod(target);
            return code;
        }

        static UnityEngine.Object FirstActive<T>(Type requested) where T : Component
        {
            var active = FoliagePoolLookupRepair.FindActiveSceneComponents<T>();
            return active.Count == 0 ? null : active[0];
        }

        static T[] AllActive<T>() where T : Component
        {
            return FoliagePoolLookupRepair.FindActiveSceneComponents<T>().ToArray();
        }
    }
}