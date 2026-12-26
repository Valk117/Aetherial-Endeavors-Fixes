using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class TrainerIdentityFix
    {
        const string SupportedSideLoader = "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052";
        const string ActivatorId = "oxpWPvh4NEO20S_f-DxovQ";
        const string TriggerId = "UrimpMbJyEy52m_H6q4g_w";
        static readonly FieldInfo activatorRegistered = typeof(EventActivator).GetField("m_uidRegistered", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo triggerRegistered = typeof(InteractionTriggerBase).GetField("m_uidRegistered", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo activatorUid = typeof(EventActivator).GetField("m_uid", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo triggerUid = typeof(InteractionTriggerBase).GetField("m_UID", BindingFlags.Instance | BindingFlags.NonPublic);
        static ManualLogSource log;
        static bool reported;

        internal static void Install(string managed, ManualLogSource logger)
        {
            log = logger;
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) { logger.LogWarning("Trainer identity fix inactive: unsupported game build."); return; }
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null || !File.Exists(side.Location)) { logger.LogWarning("Trainer identity fix inactive: SideLoader is not loaded."); return; }
                string hash;
                using (var input = File.OpenRead(side.Location)) using (var sha = SHA256.Create())
                    hash = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
                if (hash != SupportedSideLoader) { logger.LogWarning("Trainer identity fix inactive: unsupported SideLoader file."); return; }
                if (activatorRegistered == null || triggerRegistered == null || activatorRegistered.FieldType != typeof(bool) || triggerRegistered.FieldType != typeof(bool))
                    throw new InvalidOperationException("Registration fields differ from the tested build.");
                if (activatorUid == null || triggerUid == null || activatorUid.FieldType != typeof(UID) || triggerUid.FieldType != typeof(UID) || activatorUid.IsInitOnly || triggerUid.IsInitOnly)
                    throw new InvalidOperationException("Interaction ID fields differ from the tested build.");
                var type = side.GetType("SideLoader.SL_CharacterTrainer", true);
                var method = type.GetMethod("ApplyToCharacter", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, new[] { typeof(Character), typeof(bool) }, null);
                if (method == null) throw new InvalidOperationException("Trainer setup method not found.");
                new Harmony("Outwardz.AetherialEndeavorsFixes.TrainerIdentity").Patch(method,
                    transpiler: new HarmonyMethod(typeof(TrainerIdentityFix).GetMethod("Transpile", BindingFlags.Static | BindingFlags.NonPublic)));
                logger.LogInfo("Trainer interaction identity fix ready.");
            }
            catch (Exception ex) { logger.LogWarning("Trainer identity fix could not start; other fixes remain active. " + ex); }
        }

        static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            if (code.Count(i => i.opcode == OpCodes.Ldstr && Equals(i.operand, "editor/templates/TrainerTemplate")) != 1)
                throw new InvalidOperationException("Trainer clone sequence is not unique.");
            int index = code.FindIndex(i => i.opcode == OpCodes.Ldstr && Equals(i.operand, "editor/templates/TrainerTemplate"));
            if (index < 0 || code.Count <= index + 3) throw new InvalidOperationException("Trainer clone sequence missing.");
            var load = code[index + 1].operand as MethodInfo;
            var clone = code[index + 2].operand as MethodInfo;
            if (code[index + 1].opcode != OpCodes.Call || load == null || load.DeclaringType != typeof(Resources) || load.Name != "Load" || !load.IsGenericMethod || load.GetGenericArguments().Length != 1 || load.GetGenericArguments()[0] != typeof(GameObject) ||
                code[index + 2].opcode != OpCodes.Call || clone == null || clone.DeclaringType != typeof(UnityEngine.Object) || clone.Name != "Instantiate" ||
                !clone.IsGenericMethod || clone.GetGenericArguments().Length != 1 || clone.GetGenericArguments()[0] != typeof(GameObject) || code[index + 3].opcode != OpCodes.Stloc_0)
                throw new InvalidOperationException("Trainer clone sequence differs from the tested build.");
            code.InsertRange(index + 4, new[] {
                new CodeInstruction(OpCodes.Ldloc_0), new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Call, typeof(TrainerIdentityFix).GetMethod("Assign", BindingFlags.Static | BindingFlags.NonPublic))
            });
            return code;
        }

        static void Assign(GameObject clone, Character character)
        {
            try
            {
                if (!clone || !character || character.UID.IsNull) return;
                // Only the exact fresh stock trainer template. No saved quest
                // activators, registered objects or other prefab IDs are changed.
                var activators = clone.GetComponentsInChildren<InteractionActivator>(true);
                var triggers = clone.GetComponentsInChildren<InteractionTriggerBase>(true);
                if (activators.Length != 1 || triggers.Length != 1) return;
                var activator = activators[0]; var trigger = triggers[0];
                if (!activator || !trigger || activator.IsSavable || (string)activator.UID != ActivatorId || (string)trigger.Uid != TriggerId) return;
                if ((bool)activatorRegistered.GetValue(activator) || (bool)triggerRegistered.GetValue(trigger)) return;
                // SideLoader distributes the same character UID to host and
                // client before applying this template. Do not use random IDs.
                string owner = character.UID;
                activatorUid.SetValue(activator, new UID("AEF.Trainer.Activator." + owner));
                triggerUid.SetValue(trigger, new UID("AEF.Trainer.Trigger." + owner));
                // Normal StartInit performs registration with these new IDs.
                if (!reported && log != null) { reported = true; log.LogInfo("Assigned unique trainer interaction IDs before registration; network and save settings were preserved."); }
            }
            catch (Exception ex) { if (log != null) log.LogWarning("Trainer identity setup failed: " + ex); }
        }
    }
}
