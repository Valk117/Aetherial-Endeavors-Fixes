using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class SpellslingerHitFix
    {
        internal const string Owner = "Outwardz.AetherialEndeavorsFixes.SpellslingerHit";
        static string Hash(string file)
        {
            using (var stream = File.OpenRead(file)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        internal static void Install(string managed, ManualLogSource logger)
        {
            var harmony = new Harmony(Owner); harmony.UnpatchSelf();
            try
            {
                const string name = "AscendedClass.MagesDamageManager+Character_OnReceiveHit";
                var assemblies = AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetType(name, false) != null).ToArray();
                if (assemblies.Length == 0) return;
                if (assemblies.Length != 1 || Hash(assemblies[0].Location) != "aecfd8b2e133b35023a0960bf3226337e43d8562a73a05ac3769730c483670de" ||
                    Hash(Path.Combine(managed, "Assembly-CSharp.dll")) != "01acb2e4bf1026868f021233bbd923f50a4d971e24582412879cca955f7adfa7")
                    throw new InvalidOperationException("Trainers or game assembly differs from the verified build.");
                var method = AccessTools.Method(assemblies[0].GetType(name, true), "Prefix", new[] {
                    typeof(Character), typeof(Weapon), typeof(float), typeof(DamageList), typeof(UnityEngine.Vector3), typeof(UnityEngine.Vector3),
                    typeof(float), typeof(float), typeof(Character), typeof(float) });
                if (method == null || method.ReturnType != typeof(void)) throw new InvalidOperationException("Unsupported Spellslinger hit-handler signature.");
                harmony.Patch(method, transpiler: new HarmonyMethod(typeof(SpellslingerHitFix), "Transpile"));
                logger.LogInfo("Spellslinger hit fix ready: Bolt Draw accepts an empty main hand without interrupting incoming hits.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Spellslinger hit correction inactive; original handler retained. " + ex);
            }
        }
        // The original comparison only excludes bows. An empty main hand is
        // also not a bow: retain the normal unarmed Bolt Draw follow-up instead
        // of dereferencing a missing weapon or skipping native hit processing.
        internal static bool IsBow(Weapon weapon) { return weapon && (int)weapon.Type == 200; }
        internal static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var getter = AccessTools.PropertyGetter(typeof(Character), "CurrentWeapon");
            var type = AccessTools.Field(typeof(Weapon), "Type");
            var matches = new List<int>();
            for (int n = 1; n + 2 < code.Count; n++)
                if (code[n - 1].Calls(getter) && code[n].opcode == OpCodes.Ldfld && Equals(code[n].operand, type) &&
                    code[n + 1].opcode == OpCodes.Ldc_I4 && Equals(code[n + 1].operand, 200) &&
                    (code[n + 2].opcode == OpCodes.Beq || code[n + 2].opcode == OpCodes.Beq_S)) matches.Add(n);
            if (matches.Count != 1) throw new InvalidOperationException("Spellslinger bow-test instruction shape differs from the verified handler.");
            int index = matches[0];
            if (code[index + 1].labels.Count != 0 || code[index + 1].blocks.Count != 0)
                throw new InvalidOperationException("Unexpected branch or exception boundary inside Spellslinger bow test.");
            var safe = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SpellslingerHitFix), "IsBow"));
            safe.labels.AddRange(code[index].labels); safe.blocks.AddRange(code[index].blocks);
            code[index] = safe;
            code[index + 2].opcode = code[index + 2].opcode == OpCodes.Beq_S ? OpCodes.Brtrue_S : OpCodes.Brtrue;
            code.RemoveAt(index + 1);
            return code;
        }
    }
}
