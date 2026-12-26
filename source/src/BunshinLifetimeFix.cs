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
    internal static class BunshinLifetimeFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.BunshinLifetime";
        static MethodInfo nativeDamage;
        static Action<Character, float, Vector3, bool> damageCall;
        internal static void Install(string managed, ManualLogSource log)
        {
            Harmony h = null;
            try
            {
                if (Hash(Path.Combine(managed, "Assembly-CSharp.dll")) != ChampionsKnown.GameHash) return;
                var a = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(x => x.GetName().Name == "TrainersOfAurai");
                if (a == null) return;
                if (Hash(a.Location) != "aecfd8b2e133b35023a0960bf3226337e43d8562a73a05ac3769730c483670de")
                    throw new InvalidOperationException("Unsupported Trainers of Aurai clone build.");
                var type = a.GetType("Shinobi.ShinobiSkills", true);
                nativeDamage = AccessTools.DeclaredMethod(typeof(Character), "ReceiveDamage", new[] { typeof(float), typeof(Vector3), typeof(bool) });
                if (nativeDamage == null || nativeDamage.ReturnType != typeof(void)) throw new InvalidOperationException("Native damage API changed.");
                damageCall = (Action<Character, float, Vector3, bool>)Delegate.CreateDelegate(typeof(Action<Character, float, Vector3, bool>), nativeDamage);
                var ranged = type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic).Single(x => x.Name.StartsWith("<SummonBunshinRanged>"));
                var melee = type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic).Single(x => x.Name.StartsWith("<SummonBunshinMelee>"));
                h = new Harmony(Owner);
                h.Patch(AccessTools.DeclaredMethod(ranged, "MoveNext"), transpiler: new HarmonyMethod(typeof(BunshinLifetimeFix), "Ranged"));
                h.Patch(AccessTools.DeclaredMethod(melee, "MoveNext"), transpiler: new HarmonyMethod(typeof(BunshinLifetimeFix), "Melee"));
                log.LogInfo("Shinobi clone lifetime fix ready: expired or despawned clones are not damaged again; living clones retain native expiration.");
            }
            catch (Exception ex)
            {
                if (h != null) h.UnpatchSelf();
                log.LogWarning("Shinobi clone lifetime fix could not start; original clone handling retained. " + ex);
            }
        }
        static string Hash(string path)
        {
            using (var f = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        }
        static IEnumerable<CodeInstruction> Ranged(IEnumerable<CodeInstruction> code) { return Replace(code, 2); }
        static IEnumerable<CodeInstruction> Melee(IEnumerable<CodeInstruction> code) { return Replace(code, 1); }
        internal static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> input, int expected)
        {
            var code = input.ToList();
            var native = nativeDamage;
            var safe = typeof(BunshinLifetimeFix).GetMethod("Expire", BindingFlags.NonPublic | BindingFlags.Static);
            int count = 0;
            foreach (var i in code) if (i.Calls(native)) { i.opcode = OpCodes.Call; i.operand = safe; count++; }
            if (count != expected) throw new InvalidOperationException("Unexpected Shinobi clone expiration calls.");
            return code;
        }
        static void Expire(Character clone, float damage, Vector3 hit, bool syncIfClient)
        {
            if (!clone || clone.IsDead || !clone.photonView) return;
            damageCall(clone, damage, hit, syncIfClient);
        }
    }
}
