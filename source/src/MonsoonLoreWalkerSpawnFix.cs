using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using SideLoader;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AetherialEndeavorsFixes
{
    internal static class MonsoonLoreWalkerSpawnFix
    {
        private const string Trainer = "iggy.trainer.lorewalker.monsoon";
        private const string SupportedAssembly =
            "aecfd8b2e133b35023a0960bf3226337e43d8562a73a05ac3769730c483670de";
        private static Character spawnedTrainer;
        private static Scene trainerScene;

        internal static void Install(ManualLogSource log)
        {
            try
            {
                var assembly = AppDomain.CurrentDomain.GetAssemblies()
                    .SingleOrDefault(candidate => candidate.GetName().Name == "TrainersOfAurai");
                if (assembly == null) return;
                using (var file = File.OpenRead(assembly.Location))
                using (var sha = SHA256.Create())
                {
                    string hash = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
                    if (hash != SupportedAssembly) return;
                }

                // CharacterHelpers has a static initializer that requires the content pack to be loaded.
                // Hook the template's spawn method instead to avoid initializing the helper early.
                var template = typeof(SL_Character);
                var spawn = AccessTools.DeclaredMethod(template, "Spawn",
                    new[] { typeof(Vector3), typeof(Vector3), typeof(string), typeof(string) });
                if (spawn == null || spawn.IsStatic || spawn.ReturnType != typeof(Character))
                    throw new MissingMethodException(template.FullName, "Spawn");
                new Harmony("Outwardz.AetherialEndeavorsFixes.MonsoonLoreWalker").Patch(spawn,
                    prefix: new HarmonyMethod(typeof(MonsoonLoreWalkerSpawnFix), "ReuseTrainer"),
                    postfix: new HarmonyMethod(typeof(MonsoonLoreWalkerSpawnFix), "RememberTrainer"));
                SceneManager.sceneUnloaded += ClearTrainer;
                log.LogInfo("Monsoon Lore-Walker Proboina spawn repair ready.");
            }
            catch (Exception error)
            {
                log.LogWarning("Monsoon Lore-Walker Proboina spawn repair could not start. " + error);
            }
        }

        private static bool ReuseTrainer(SL_Character __instance, ref Character __result, out Scene __state)
        {
            __state = default(Scene);
            if (__instance.UID != Trainer) return true;
            var scene = SceneManager.GetActiveScene();
            if (scene.name != "Monsoon" || !scene.isLoaded) return true;
            if (spawnedTrainer && trainerScene == scene)
            {
                __result = spawnedTrainer;
                return false;
            }

            __state = scene;
            return true;
        }

        private static void RememberTrainer(Character __result, Scene __state)
        {
            // SideLoader returns the actor before it appears in the character registry.
            if (!__result || !__state.IsValid() || !__state.isLoaded) return;
            spawnedTrainer = __result;
            trainerScene = __state;
        }

        private static void ClearTrainer(Scene scene)
        {
            if (scene != trainerScene) return;
            spawnedTrainer = null;
            trainerScene = default(Scene);
        }
    }
}
