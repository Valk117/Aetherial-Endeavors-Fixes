using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class BergTrainerIdentityFix
    {
        const string StockActivator = "oxpWPvh4NEO20S_f-DxovQ";
        const string StockTrigger = "UrimpMbJyEy52m_H6q4g_w";
        static readonly FieldInfo ActivatorUid = AccessTools.Field(typeof(EventActivator), "m_uid");
        static readonly FieldInfo ActivatorRegistered = AccessTools.Field(typeof(EventActivator), "m_uidRegistered");
        static readonly FieldInfo TriggerUid = AccessTools.Field(typeof(InteractionTriggerBase), "m_UID");
        static readonly FieldInfo TriggerRegistered = AccessTools.Field(typeof(InteractionTriggerBase), "m_uidRegistered");

        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.BergTrainerIdentity");
            try
            {
                if (ActivatorUid == null || ActivatorUid.FieldType != typeof(UID) || TriggerUid == null || TriggerUid.FieldType != typeof(UID) ||
                    ActivatorRegistered == null || ActivatorRegistered.FieldType != typeof(bool) || TriggerRegistered == null || TriggerRegistered.FieldType != typeof(bool))
                    throw new InvalidOperationException("Trainer interaction registration fields changed.");
                harmony.Patch(AccessTools.DeclaredMethod(typeof(EventActivator), "RegisterUID", Type.EmptyTypes),
                    prefix: new HarmonyMethod(typeof(BergTrainerIdentityFix), "AssignActivator"));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(InteractionTriggerBase), "RegisterUID", Type.EmptyTypes),
                    prefix: new HarmonyMethod(typeof(BergTrainerIdentityFix), "AssignTrigger"));
                log.LogInfo("Berg trainer identity fix ready for Laura and the Juggernaut.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Berg trainer identity fix could not start. " + error);
            }
        }

        static Character TemplateOwner(Component interaction, Transform template)
        {
            if (!template || template.name != "TrainerTemplate(Clone)" || interaction.gameObject.scene.name != "Berg") return null;
            var parent = template.parent;
            if (!parent) return null;
            string role = parent.root.name;
            if (role != "UNPC_Laura" && role != "UNPC_The Juggernaut") return null;
            var character = parent.GetComponent<Character>();
            return character && !character.UID.IsNull ? character : null;
        }

        static void AssignActivator(EventActivator __instance)
        {
            if (!(__instance is InteractionActivator) || __instance.name != "InteractionActivatorSettings" ||
                (string)__instance.UID != StockActivator || (bool)ActivatorRegistered.GetValue(__instance)) return;
            var npc = __instance.transform.parent;
            if (!npc || npc.name != "NPC") return;
            var owner = TemplateOwner(__instance, npc.parent);
            if (owner) ActivatorUid.SetValue(__instance, new UID("AEF.Trainer.Activator." + owner.UID));
        }

        static void AssignTrigger(InteractionTriggerBase __instance)
        {
            if (__instance.name != "InteractionAccessPoint" || (string)__instance.Uid != StockTrigger ||
                (bool)TriggerRegistered.GetValue(__instance)) return;
            var owner = TemplateOwner(__instance, __instance.transform.parent);
            if (owner) TriggerUid.SetValue(__instance, new UID("AEF.Trainer.Trigger." + owner.UID));
        }
    }
}
