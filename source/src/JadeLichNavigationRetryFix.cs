using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace AetherialEndeavorsFixes
{
    internal static class JadeLichNavigationRetryFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.JadeLichNavigationRetry";
        const string Scene = "Hallowed_Dungeon4_Interior";
        const string UID = "8sjFFBPMvkuJcrcyIYs-KA";
        static ManualLogSource log;
        static bool reported;
        static Action<CharacterAI> clearMovement;

        internal static void Install(string managed, ManualLogSource logger)
        {
            log = logger;
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var h = new Harmony(Owner);
            try
            {
                clearMovement = (Action<CharacterAI>)Delegate.CreateDelegate(typeof(Action<CharacterAI>), AccessTools.Method(typeof(CharacterAI), "ClearMovementData"));
                h.Patch(AccessTools.Method(typeof(CharacterAI), "Update"), transpiler: new HarmonyMethod(typeof(JadeLichNavigationRetryFix), "Rewrite"));
                log.LogInfo("Jade Lich merchant navigation retry guard ready.");
            }
            catch (Exception ex)
            {
                h.UnpatchSelf();
                log.LogWarning("Jade Lich navigation retry guard inactive; original behavior retained. " + ex);
            }
        }

        static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> input)
        {
            var code = new List<CodeInstruction>(input);
            var setter = AccessTools.PropertySetter(typeof(Behaviour), "enabled");
            var field = AccessTools.Field(typeof(CharacterAI), "m_navMeshAgent");
            int found = 0;
            for (int i = 2; i < code.Count; i++)
                if (code[i].Calls(setter) && code[i - 1].opcode == OpCodes.Ldc_I4_1 && code[i - 2].LoadsField(field))
                {
                    code[i].opcode = OpCodes.Call;
                    code[i].operand = AccessTools.Method(typeof(JadeLichNavigationRetryFix), "SetGroundedAgent");
                    found++;
                }
            if (found != 1) throw new InvalidOperationException("Unexpected grounded navigation enable sites: " + found);
            return code;
        }

        static bool MatchesMerchant(NavMeshAgent agent)
        {
            if (!agent || agent.gameObject.scene.name != Scene || !agent.name.StartsWith("LichJade_", StringComparison.Ordinal)) return false;
            var character = agent.GetComponent<Character>();
            return character && character.Alive && character.UID.ToString() == UID && character.Faction == Character.Factions.Merchants && agent.transform.parent && agent.transform.parent.name == "_Statics" && agent.transform.root.name == "AISquadManagerStructure";
        }

        static bool HasSurface(NavMeshAgent agent)
        {
            NavMeshHit hit;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            return NavMesh.SamplePosition(agent.transform.position, out hit, Mathf.Max(2f, agent.height * 2f), filter);
        }

        static void SetGroundedAgent(NavMeshAgent agent, bool enabled)
        {
            // Preserve all remaining native AI/quest/dialogue updates. Only
            // omit this failed enable retry for the identified friendly merchant.
            // Native activation resumes when a matching surface is available;
            // hostile or other characters always use the ordinary setter.
            if (enabled && agent && !agent.enabled && MatchesMerchant(agent) && !agent.isOnNavMesh && !HasSurface(agent))
            {
                // Native AI normally refreshes movement after enabling the agent.
                // While activation is deferred, clear stale root-motion input too.
                clearMovement(agent.GetComponent<CharacterAI>());
                if (!reported && log != null)
                {
                    reported = true;
                    log.LogInfo("Jade Lich merchant has no nearby matching navigation surface; deferred its failed grounded-agent enable retry.");
                }
                return;
            }
            agent.enabled = enabled;
        }
    }
}
