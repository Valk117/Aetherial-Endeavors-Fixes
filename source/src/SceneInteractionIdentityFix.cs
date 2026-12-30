using System;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class SceneInteractionIdentityFix
    {
        const string MenuScene = "MainMenu_Empty";
        const string MenuBoat = "_TitleScreenLoader/StartScreen_DEFED_B(Clone)/mdl_env_titleScreenDLC_B/Assets/Vista/prf_env_calderaTowerBoatA/GetAwayFromBoat";
        const string Quarters = "AntiqueField_Dungeon1";
        const string OutsideCommutator = "Environment/AreaSwitches/commutator-Outside";

        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.SceneInteractionIdentity");
            try
            {
                var activator = RegisterMethod(typeof(EventActivator), "m_uid");
                var trigger = RegisterMethod(typeof(InteractionTriggerBase), "m_UID");
                harmony.Patch(activator, prefix: new HarmonyMethod(typeof(SceneInteractionIdentityFix), "AssignActivator"));
                harmony.Patch(trigger, prefix: new HarmonyMethod(typeof(SceneInteractionIdentityFix), "AssignTrigger"));
                log.LogInfo("Abandoned Living Quarters and title-screen interaction identity repairs ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Scene interaction identity repair could not start. " + error);
            }
        }

        static System.Reflection.MethodInfo RegisterMethod(Type owner, string uidField)
        {
            var register = AccessTools.DeclaredMethod(owner, "RegisterUID", Type.EmptyTypes);
            var uid = AccessTools.DeclaredField(owner, uidField);
            var registered = AccessTools.DeclaredField(owner, "m_uidRegistered");
            if (register == null || uid == null || uid.FieldType != typeof(UID) ||
                registered == null || registered.FieldType != typeof(bool))
                throw new InvalidOperationException("Interaction registration layout changed for " + owner.Name + ".");
            return register;
        }

        static bool AtPath(Transform node, string path)
        {
            int end = path.Length;
            while (node && end > 0)
            {
                int slash = path.LastIndexOf('/', end - 1);
                int length = end - slash - 1;
                string name = node.name;
                if (length != name.Length || string.CompareOrdinal(path, slash + 1, name, 0, length) != 0) return false;
                node = node.parent;
                end = Math.Max(0, slash);
            }
            return end == 0 && !node;
        }

        static void AssignActivator(EventActivator __instance, ref UID ___m_uid, bool ___m_uidRegistered)
        {
            if (___m_uidRegistered) return;
            string id = ___m_uid;
            if (id == "9RppgJPQi0ixa7LjQY-zBQ" && __instance is InteractionActivator &&
                __instance.gameObject.scene.name == MenuScene &&
                AtPath(__instance.transform, MenuBoat + "/DialogueTemplate_Approach/NPC/InteractionActivatorSettings"))
            {
                ___m_uid = new UID("AEF.TitleBoat.Approach");
                return;
            }

            // The train-side pair remains the owner of the existing serialized IDs.
            if (id == "FE9CP5U1KUWWpGQ2qL1dsA" && __instance is InteractionActivatorCommutator &&
                __instance.gameObject.scene.name == Quarters && AtPath(__instance.transform, OutsideCommutator))
                ___m_uid = new UID("AEF.Quarters.Outside.Commutator");
            else if (id == "tJyI_BrrB0id94tW5hT8vA" && __instance is InteractionActivator &&
                __instance.gameObject.scene.name == Quarters && AtPath(__instance.transform, OutsideCommutator + "/activator"))
                ___m_uid = new UID("AEF.Quarters.Outside.Activator");
        }

        static void AssignTrigger(InteractionTriggerBase __instance, ref UID ___m_UID, bool ___m_uidRegistered)
        {
            if (___m_uidRegistered || (string)___m_UID != "qPhVyxvhgkGEWKlV8fT7ww" ||
                __instance.gameObject.scene.name != MenuScene ||
                (__instance.name != "InteractionAccessPoint" && __instance.name != "InteractionAccessPoint_qPhVy")) return;

            if (AtPath(__instance.transform.parent, MenuBoat + "/DialogueTemplate_Leave"))
                ___m_UID = new UID("AEF.TitleBoat.Leave");
        }
    }
}
