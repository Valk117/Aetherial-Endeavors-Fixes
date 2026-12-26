using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AetherialEndeavorsFixes
{
    internal static class AbrassarShellHorrorLifetimeFix
    {
        const string Area = "Abrassar_Dungeon4";
        const string Name = "ElattLurker_ShellHorror_NIxgJCDhDE2HlcU1YhW0Ww";
        static ManualLogSource log;

        internal static void Install(string managed, ManualLogSource logger)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.AbrassarShellHorrorLifetime");
            try
            {
                var champions = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a =>
                    a.GetName().Name == "Outward_Champions_of_Elatt" && File.Exists(a.Location));
                if (champions == null) return;
                string hash;
                using (var file = File.OpenRead(champions.Location)) using (var sha = SHA256.Create())
                    hash = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
                if (hash != ChampionsKnown.Hash110 && hash != ChampionsKnown.Hash110Fixed) return;
                var type = champions.GetType("Champions_of_Elatt.NPCs.RitualEnemySpawner", true);
                var build = AccessTools.DeclaredMethod(type, "BuildOne", new[] { typeof(string), typeof(string), typeof(string),
                    typeof(string), typeof(string), typeof(int[]), typeof(Vector3), typeof(Vector3), typeof(bool) });
                if (build == null || build.ReturnType != typeof(Character)) throw new MissingMethodException(type.FullName, "BuildOne");
                log = logger;
                harmony.Patch(build, postfix: new HarmonyMethod(typeof(AbrassarShellHorrorLifetimeFix), "OwnEncounterInScene"));
                logger.LogInfo("Abrassar Shell Horror scene ownership repair ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Abrassar Shell Horror scene ownership repair could not start. " + error);
            }
        }

        static void OwnEncounterInScene(Character __result)
        {
            var scene = SceneManager.GetActiveScene();
            if (!__result || scene.name != Area || !scene.isLoaded || __result.transform.parent ||
                __result.gameObject.scene.name != "DontDestroyOnLoad" ||
                (__result.name != Name && !__result.name.StartsWith(Name + "_", StringComparison.Ordinal))) return;

            // BuildOne unparents a clone of a persistent donor. Unity keeps it in the donor's scene
            // until moved explicitly. Put the finished encounter in its own scene so native unload
            // disposes its character and views together, including when the entire area is reloaded.
            SceneManager.MoveGameObjectToScene(__result.gameObject, scene);
            log.LogDebug("Moved the Abrassar Shell Horror from its persistent donor into the encounter scene.");
        }
    }
}
