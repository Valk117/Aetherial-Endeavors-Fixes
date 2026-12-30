using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class RoutineModDiagnostics
    {
        static bool introLeo, fireLeo;
        static ManualLogSource info;
        const string IntroLeoWarning = "Setting up an SL_CharacterTrainer (com.intromage.Leo) but no SL_SkillTree has been created for it!";
        const string NoStaticEnemies = "JohBenjiNPCWeapons: Static Enemy Container not found";

        internal static void Install(string plugins, ManualLogSource logger)
        {
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.RoutineModDiagnostics");
            var extended = FindType("SideLoader_ExtendedEffects", "SideLoader_ExtendedEffects.ExtendedEffects",
                "0f72d4dc45abac91f3d3a4b865c1e359a382d556341ccf91bd6c65bcf2d264a4", "a778f75b29cca6cf6122afd872ca5dc9843c77f9d25cfcf22a9255fa1fa6446e");
            if (extended != null)
                TryPatch(harmony, logger, extended, "DebugLogMessage", new[] { typeof(object) }, "ExtendedMessages", true);

            var npcWeapons = FindType("JohBenjiNPCWeapons", "JohBenjiNPCWeapons.DTAppend",
                "964c953253bf2e1e59f9d2008fcdd6c0ef4ba1dbbdf5bc534e579af2064b1550", "4190af76a11be867e8e9a1ffd184b936b87ed18fc134452ea33fc60cccac5193");
            if (npcWeapons != null)
                TryPatch(harmony, logger, npcWeapons, "GetCharactersFromStaticContainer", Type.EmptyTypes, "EmptyStaticContainer", true);

            var leo = Path.Combine(plugins, "MagesofAurai-MagesofAruai/SideLoader/Characters/IntroLeo.xml");
            var sideLoader = FindType("SideLoader", "SideLoader.SL",
                "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052", "d56a937169c353096818b9a73c8c2aecce65eb2c4eb291dd79d4b717494c14ec");
            introLeo = Hash(leo) == "ed1780fe5ecd597d8ae943cfa9ef243079248b9195b7737980b15871767fba29";
            fireLeo = Hash(Path.Combine(plugins,"MagesofAurai-MagesofAruai/SideLoader/Characters/FireLeo.xml")) ==
                "7f390aeb7ff1a4d2c512ab7b017545b740dd13fbcb3e93fb0d0fe9cd11089222";
            info = logger;
            if (sideLoader != null && (introLeo || fireLeo))
                TryPatch(harmony, logger, sideLoader.Assembly.GetType("SideLoader.SL_CharacterTrainer"),
                    "ApplyToCharacter", new[] { typeof(Character),typeof(bool) }, "TrainerRole", true);
        }

        static void TryPatch(Harmony harmony, ManualLogSource logger, Type type, string name, Type[] parameters, string hook, bool transpile)
        {
            try
            {
                var method = AccessTools.DeclaredMethod(type, name, parameters);
                if (method == null) throw new MissingMethodException(type.FullName, name);
                var patch = new HarmonyMethod(typeof(RoutineModDiagnostics), hook);
                if (transpile) harmony.Patch(method, transpiler: patch);
                else harmony.Patch(method, prefix: patch);
                logger.LogInfo("Reduced routine diagnostics at " + type.Name + "." + name + ".");
            }
            catch (Exception error) { logger.LogWarning("Could not adjust diagnostics at " + type.Name + "." + name + ": " + error.Message); }
        }

        // Both known informants intentionally have directions instead of a skill tree.
        // The existing ConnectTrainer repair leaves their training action disconnected.
        static IEnumerable<CodeInstruction> TrainerRole(IEnumerable<CodeInstruction> source)
        {
            var warning=AccessTools.Method(typeof(SideLoader.SL),"LogWarning",new[]{typeof(string)});
            var role=AccessTools.Method(typeof(RoutineModDiagnostics),"DescribeTrainer");
            foreach(var c in source){
                if(c.opcode==OpCodes.Call && Equals(c.operand,warning)){
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    c.operand=role;
                }
                yield return c;
            }
        }
        static void DescribeTrainer(string message,SideLoader.SL_CharacterTrainer trainer)
        {
            if(trainer.SkillTree==null && !String.IsNullOrEmpty(trainer.InitialDialogue) &&
                ((introLeo && trainer.UID=="com.intromage.Leo" && message==IntroLeoWarning) ||
                 (fireLeo && trainer.UID=="com.firehint.Leo" && message==IntroLeoWarning.Replace("com.intromage.Leo","com.firehint.Leo")))){
                info.LogInfo("Mages of Aurai directions available from "+trainer.UID+" (dialogue only).");
                return;
            }
            SideLoader.SL.LogWarning(message);
        }

        static IEnumerable<CodeInstruction> ExtendedMessages(IEnumerable<CodeInstruction> source)
        {
            var instructions = source.ToList();
            var message = AccessTools.DeclaredMethod(typeof(ManualLogSource), "LogMessage", new[] { typeof(object) });
            var site = instructions.Single(i => i.Calls(message));
            site.opcode = OpCodes.Call;
            site.operand = AccessTools.DeclaredMethod(typeof(RoutineModDiagnostics), "LogExtendedMessage");
            return instructions;
        }

        static void LogExtendedMessage(ManualLogSource logger, object message)
        {
            var text = message as string;
            if (text == "Has no equipped Item in the specified slot LeftHand" || text == "Wrong Hit Type" || text == "None Of Types Present") return;
            logger.LogMessage(message);
        }

        static IEnumerable<CodeInstruction> EmptyStaticContainer(IEnumerable<CodeInstruction> source)
        {
            var instructions = source.ToList();
            var message = AccessTools.DeclaredMethod(typeof(ManualLogSource), "LogMessage", new[] { typeof(object) });
            var site = Enumerable.Range(1, instructions.Count - 1).Single(i => instructions[i].Calls(message) &&
                instructions[i - 1].opcode == OpCodes.Ldstr && Equals(instructions[i - 1].operand, NoStaticEnemies));
            instructions[site].operand = AccessTools.DeclaredMethod(typeof(ManualLogSource), "LogDebug", new[] { typeof(object) });
            return instructions;
        }

        internal static Type FindType(string assemblyName, string fullName, params string[] hashes)
        {
            var matches = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic && a.GetName().Name == assemblyName).ToArray();
            return matches.Length == 1 && hashes.Contains(Hash(RuntimeFiles.SourcePath(matches[0]))) ? matches[0].GetType(fullName, false) : null;
        }

        static string Hash(string path)
        {
            try
            {
                return RuntimeFiles.Identity(path);
            }
            catch (IOException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
        }
    }
}
