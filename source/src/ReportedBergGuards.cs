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
    internal static class ReportedBergGuards
    {
        const string Root = "Outwardz.AetherialEndeavorsFixes.ReportedBerg.";
        static ManualLogSource log;
        static bool reportedDebug;
        static void Group(string name, Action<Harmony> install)
        {
            var h = new Harmony(Root + name); h.UnpatchSelf();
            try { install(h); log.LogInfo("Reported " + name + " compatibility ready."); }
            catch (Exception ex) { h.UnpatchSelf(); log.LogWarning("Reported " + name + " compatibility inactive; original behavior retained. " + ex); }
        }
        static Assembly Supported(string name, string expected)
        {
            var a = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(x => x.GetName().Name == name);
            if (a == null) throw new InvalidOperationException("Optional assembly not loaded: " + name);
            using (var stream = File.OpenRead(a.Location)) using (var sha = SHA256.Create())
                if (BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() != expected)
                    throw new InvalidOperationException("Unsupported " + name + " assembly.");
            return a;
        }
        internal static void Install(string managed, ManualLogSource logger)
        {
            log = logger;
            if (!DonorSceneFixes.SupportedGame(managed)) { log.LogWarning("Reported Berg guards inactive: unsupported game build."); return; }
            if (AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "TrainersOfAurai"))
                Group("Trainers", h =>
                {
                    var a = Supported("TrainersOfAurai", "aecfd8b2e133b35023a0960bf3226337e43d8562a73a05ac3769730c483670de");
                    var icon = AccessTools.Method(a.GetType("Shinobi.ShinobiNinjutsuManager+LevelAttackSkill_QuickSlotIcon", true), "Prefix");
                    var delay = AccessTools.Method(a.GetType("WhispererClass.MadDamageManager", true), "GetDelayedDamage");
                    if (icon == null || icon.ReturnType != typeof(bool) || delay == null || delay.ReturnType != typeof(float)) throw new InvalidOperationException("Unexpected reported trainer methods.");
                    h.Patch(icon, prefix: new HarmonyMethod(typeof(ReportedBergGuards), "BeforeIcon"));
                    h.Patch(delay, prefix: new HarmonyMethod(typeof(ReportedBergGuards), "BeforeDelay"));
                });
            Group("DebugStatus", h => h.Patch(AccessTools.Method(typeof(StatusEffectManager), "ProcessUpdate"), transpiler: new HarmonyMethod(typeof(ReportedBergGuards), "DebugStatus")));
            Group("SummonQuest", h =>
            {
                foreach (var name in new[] { "OnEnable", "OnDisable" })
                    h.Patch(AccessTools.Method(typeof(CharacterAI), name), transpiler: new HarmonyMethod(typeof(ReportedBergGuards), "QuestReference"));
            });
            if (AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "CrusadersEquipment"))
                Group("RangerHermit", h =>
                {
                    var a = Supported("CrusadersEquipment", "c258f802703c130640bd2af59736d2f704f41fc287af66295f0e8f82436f961f");
                    var method = AccessTools.Method(a.GetType("CrusadersEquipment.RangerHermitNPC", true), "SetupClientSide");
                    if (method == null || method.ReturnType != typeof(object)) throw new InvalidOperationException("Unexpected Ranger Hermit setup.");
                    h.Patch(method, transpiler: new HarmonyMethod(typeof(ReportedBergGuards), "RangerMerchant"));
                });
        }
        static bool BeforeIcon(LevelAttackSkill __1, ref bool __result)
        {
            if (__1 && (__1.ItemID != -2141 || (__1.OwnerCharacter && __1.OwnerCharacter.StatusEffectMngr &&
                __1.OwnerCharacter.Inventory && __1.OwnerCharacter.Inventory.SkillKnowledge))) return true;
            // Ownerless prefabs are legitimate icon fallbacks during UI loading.
            // Let the native LevelAttackSkill getter choose its ordinary icon.
            __result = true;
            return false;
        }
        static bool BeforeDelay(Character __0, DamageList __2, ref float __result)
        {
            if (__2 != null && __0 && __0.Inventory && __0.Inventory.SkillKnowledge && __0.StatusEffectMngr) return true;
            // A scalar environmental hit has no typed damage list. Deferring
            // zero damage leaves the caller's full immediate hit untouched.
            __result = 0f;
            return false;
        }
        static StatusEffect AddDebugStatus(StatusEffectManager manager, StatusEffect status, Character dealer)
        {
            if (status) return manager.AddStatusEffect(status, dealer);
            if (!reportedDebug) { reportedDebug = true; log.LogInfo("Debug test-status shortcut had no assigned test status; no status was dispatched."); }
            return null;
        }
        static IEnumerable<CodeInstruction> DebugStatus(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var original = AccessTools.Method(typeof(StatusEffectManager), "AddStatusEffect", new[] { typeof(StatusEffect), typeof(Character) });
            var sites = code.Where(c => c.Calls(original)).ToArray();
            if (sites.Length != 1 || !code.Any(c => c.opcode == OpCodes.Ldfld && c.operand is FieldInfo && ((FieldInfo)c.operand).Name == "TestStatusEffect"))
                throw new InvalidOperationException("Debug status dispatch differs from the supported layout.");
            sites[0].opcode = OpCodes.Call; sites[0].operand = AccessTools.Method(typeof(ReportedBergGuards), "AddDebugStatus");
            return code;
        }
        static string QuestID(QuestEventReference reference) { return reference == null ? null : reference.EventUID; }
        static IEnumerable<CodeInstruction> QuestReference(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var getter = AccessTools.PropertyGetter(typeof(QuestEventReference), "EventUID");
            var sites = code.Where(c => c.Calls(getter)).ToArray();
            if (sites.Length != 3) throw new InvalidOperationException("AI quest-reference layout changed.");
            foreach (var site in sites) { site.opcode = OpCodes.Call; site.operand = AccessTools.Method(typeof(ReportedBergGuards), "QuestID"); }
            return code;
        }
        static IEnumerable<CodeInstruction> RangerMerchant(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = instructions.ToList();
            int add = code.FindIndex(c => c.operand is MethodInfo && ((MethodInfo)c.operand).IsGenericMethod &&
                ((MethodInfo)c.operand).Name == "AddComponent" && ((MethodInfo)c.operand).GetGenericArguments().Single().Name == "PriceModifier");
            int start = add - 2;
            int end = code.FindIndex(c => c.opcode == OpCodes.Stfld && c.operand is FieldInfo && ((FieldInfo)c.operand).Name == "BuyMultiplierAdded") + 1;
            var gameObject = AccessTools.PropertyGetter(typeof(Component), "gameObject");
            if (start < 0 || end <= add || !code[start + 1].Calls(gameObject) || code[start].opcode != OpCodes.Ldloc_S ||
                !(code[start].operand is LocalBuilder) || ((LocalBuilder)code[start].operand).LocalType != typeof(Merchant) ||
                code.Skip(start).Take(end - start).Any(c => c.blocks.Count != 0))
                throw new InvalidOperationException("Ranger Hermit price modifier layout changed.");
            var skip = generator.DefineLabel(); code[end].labels.Add(skip);
            var load = new CodeInstruction(code[start].opcode, code[start].operand); load.labels.AddRange(code[start].labels); code[start].labels.Clear();
            code.InsertRange(start, new[] { load, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(UnityEngine.Object), "op_Implicit")), new CodeInstruction(OpCodes.Brfalse, skip) });
            return code;
        }
    }
}
