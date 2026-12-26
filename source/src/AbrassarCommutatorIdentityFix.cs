using System;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class AbrassarCommutatorIdentityFix
    {
        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.AbrassarCommutatorIdentity");
            try
            {
                var register = AccessTools.DeclaredMethod(typeof(EventActivator), "RegisterUID", Type.EmptyTypes);
                var uid = AccessTools.DeclaredField(typeof(EventActivator), "m_uid");
                var registered = AccessTools.DeclaredField(typeof(EventActivator), "m_uidRegistered");
                if (register == null || uid == null || uid.FieldType != typeof(UID) ||
                    registered == null || registered.FieldType != typeof(bool))
                    throw new InvalidOperationException("Interaction registration layout changed.");
                harmony.Patch(register, prefix: new HarmonyMethod(typeof(AbrassarCommutatorIdentityFix), "AssignUniqueId"));
                log.LogInfo("Abrassar dungeon switch identity repair ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Abrassar dungeon switch identity repair could not start. " + error);
            }
        }

        static void AssignUniqueId(EventActivator __instance, ref UID ___m_uid, bool ___m_uidRegistered)
        {
            if (___m_uidRegistered || (string)___m_uid != "_Commutator" || !(__instance is InteractionActivatorCommutator) ||
                __instance.gameObject.scene.name != "Abrassar_Dungeon4") return;

            // The first switch owns the legacy save ID. The other three could never register under it.
            switch (__instance.name)
            {
                case "Commutator (2)": ___m_uid = new UID("Abrassar_Dungeon4_Commutator_2"); break;
                case "Commutator (3)": ___m_uid = new UID("Abrassar_Dungeon4_Commutator_3"); break;
                case "Commutator (4)": ___m_uid = new UID("Abrassar_Dungeon4_Commutator_4"); break;
            }
        }
    }
}
