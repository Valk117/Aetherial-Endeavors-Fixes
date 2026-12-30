using System;
using BepInEx.Logging;
using HarmonyLib;
using NodeCanvas.DialogueTrees;
using NodeCanvas.Framework;
using NodeCanvas.Tasks.Actions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AetherialEndeavorsFixes
{
    internal static class HeroicPeacemakerFootprintsFix
    {
        const string Footprints = "Clue_HK_HeroPeace_02";
        const string FootprintsSeen = "Ec3rzMnmxkKGFuPC1bkr7Q";
        static ManualLogSource log;

        internal static void Install(string managed, ManualLogSource logger)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            log = logger;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.HeroicPeacemakerFootprints");
            try
            {
                var method = AccessTools.DeclaredMethod(typeof(ConditionNode), "OnExecute", new[] { typeof(Component), typeof(IBlackboard) });
                if (method == null || method.ReturnType != typeof(Status))
                    throw new MissingMethodException(typeof(ConditionNode).FullName, "OnExecute");
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(HeroicPeacemakerFootprintsFix), "FinishFootprintClue"));
                log.LogInfo("Heroic Peacemaker footprint dialogue ending repair ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Heroic Peacemaker footprint dialogue ending repair could not start. " + error);
            }
        }

        static bool FinishFootprintClue(ConditionNode __instance, ref Status __result)
        {
            if (SceneManager.GetActiveScene().name != "Abrassar" || __instance.outConnections.Count != 0 ||
                __instance.condition != null || __instance.inConnections.Count != 2) return true;

            var tree = __instance.graph as DialogueTreeExt;
            if (!tree || tree.name != "DialogueTree DialogueTreeExt" || tree.allNodes.Count != 4 ||
                !(tree.allNodes[0] is ConditionNode) || !ReferenceEquals(tree.primeNode, tree.allNodes[0]) ||
                !ReferenceEquals(tree.allNodes[3], __instance)) return true;

            var action = tree.allNodes[1] as ActionNode;
            var statement = tree.allNodes[2] as StatementNodeExt;
            var quest = action == null ? null : action.action as SendQuestEvent;
            if (statement == null || statement.statement == null || statement.statement.meta != Footprints ||
                quest == null || quest.QuestEventRef == null || quest.QuestEventRef.EventUID != FootprintsSeen ||
                tree.primeNode.outConnections.Count != 2 || !LeadsTo(tree.primeNode, 0, action) ||
                !LeadsTo(tree.primeNode, 1, __instance) || !LeadsTo(action, 0, statement) ||
                !LeadsTo(statement, 0, __instance)) return true;

            // Both authored branches use this empty terminal node. Finish like the native FinishNode.
            __result = Status.Success;
            tree.Stop(true);
            log.LogDebug("Completed the Heroic Peacemaker footprint clue at its terminal node.");
            return false;
        }

        static bool LeadsTo(Node source, int index, Node destination)
        {
            return source.outConnections.Count > index && ReferenceEquals(source.outConnections[index].targetNode, destination);
        }

    }
}
