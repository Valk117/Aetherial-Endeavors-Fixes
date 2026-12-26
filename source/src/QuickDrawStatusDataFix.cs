using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class QuickDrawStatusDataFix
    {
        const string Owner = "Outwardz.AetherialEndeavorsFixes.QuickDrawStatusData";
        static readonly FieldInfo totalData = AccessTools.Field(typeof(StatusEffect), "m_totalData");
        static ManualLogSource log;
        static readonly HashSet<string> reported = new HashSet<string>();
        static bool handgunSupported, pistolSupported;
        static string Hash(string file)
        {
            using (var stream = File.OpenRead(file)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            var harmony = new Harmony(Owner);
            try
            {
                string trainers = Path.Combine(plugins, "IggyTheMad-TrainersOfAurai/TrainersOfAurai.dll");
                string definition = Path.Combine(plugins, "stormcancer-Classfixes_Part_1/SideLoader/StatusEffects/-35459_QuickDraw/QuickDraw (-35459).xml");
                if (!File.Exists(trainers) || !File.Exists(definition)) { logger.LogInfo("QuickDraw loaded-data repair inactive: supported combined definitions are not installed."); return; }
                if (Hash(trainers) != "aecfd8b2e133b35023a0960bf3226337e43d8562a73a05ac3769730c483670de" ||
                    Hash(definition) != "775ca69b235ce2325a22b2b4632e6f962a99655445b33474528752c17901a21b" ||
                    Hash(Path.Combine(managed, "Assembly-CSharp.dll")) != "01acb2e4bf1026868f021233bbd923f50a4d971e24582412879cca955f7adfa7")
                    throw new InvalidOperationException("Unsupported QuickDraw definitions or game build.");
                if (totalData == null || totalData.FieldType != typeof(StatusData.EffectData[]))
                    throw new InvalidOperationException("Unexpected status data cache layout.");
                log = logger;
                string handgun = Path.Combine(plugins, "stormcancer-Classfixes_Part_1/SideLoader/StatusEffects/-35457_Spell Bullet Handgun/Spell Bullet Handgun (-35457).xml");
                string pistol = Path.Combine(plugins, "stormcancer-Classfixes_Part_1/SideLoader/StatusEffects/-35458_Spell Bullet/Spell Bullet (-35458).xml");
                handgunSupported = File.Exists(handgun) && Hash(handgun) == "9d673cd302fe4cba9d9916c88eb312cab77950ca880b0596ac6e64c64ccc9215";
                pistolSupported = File.Exists(pistol) && Hash(pistol) == "4537ad7ebbe6361c837b377d5764f8076b98f87ef925b5b985241d26901d6b54";
                harmony.Patch(AccessTools.Method(typeof(StatusEffect), "CompileData", new[] { typeof(StatusData) }),
                    prefix: new HarmonyMethod(typeof(QuickDrawStatusDataFix), "BeforeCompile"));
                logger.LogInfo("Spellslinger loaded-data repair ready: QuickDraw=True, right magazine=" + handgunSupported + ", left magazine=" + pistolSupported + ".");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("QuickDraw loaded-data repair inactive; original behavior retained. " + ex);
            }
        }
        static void BeforeCompile(StatusEffect __instance, StatusData __0)
        {
            if (TryRepair(__instance, __0) && reported.Add(__instance.IdentifierName))
            {
                log.LogInfo("Restored an empty Spellslinger status stack from its verified current effect data: " + __instance.IdentifierName + ".");
            }
        }
        internal static bool TryRepair(StatusEffect status, StatusData incoming)
        {
            if (!status || incoming == null || incoming.EffectsData == null || incoming.EffectsData.Length != 0 ||
                status.StatusData == null || ReferenceEquals(incoming, status.StatusData)) return false;
            int expected;
            Type effectType;
            if (status.GetType() == typeof(Disease) && status.IdentifierName == "QuickDraw" &&
                (status.name.StartsWith("-35456_QuickDraw", StringComparison.Ordinal) || status.name.StartsWith("-35459_QuickDraw", StringComparison.Ordinal)))
            { expected = 4; effectType = typeof(AddStatusEffect); }
            else if (handgunSupported && status.GetType() == typeof(StatusEffect) && status.IdentifierName == "Spell Bullet Handgun" &&
                (status.name.StartsWith("-35455_Spell Bullet Handgun", StringComparison.Ordinal) || status.name.StartsWith("-35457_Spell Bullet Handgun", StringComparison.Ordinal)))
            { expected = 1; effectType = typeof(RemoveStatusEffect); }
            else if (pistolSupported && status.GetType() == typeof(StatusEffect) && status.IdentifierName == "Spell Bullet" &&
                (status.name.StartsWith("-35457_Spell Bullet", StringComparison.Ordinal) || status.name.StartsWith("-35458_Spell Bullet", StringComparison.Ordinal)))
            { expected = 2; effectType = typeof(RemoveStatusEffect); }
            else return false;
            var current = status.StatusData;
            var signature = current.EffectSignature;
            var cache = (StatusData.EffectData[])totalData.GetValue(status);
            if (!signature || !ReferenceEquals(incoming.EffectSignature, signature) || signature.name != "SIGNATURE_" + status.IdentifierName ||
                signature.Effects == null || signature.Effects.Count != expected ||
                signature.Effects.Any(e => !e || e.GetType() != effectType) ||
                current.EffectsData == null || current.EffectsData.Length != expected || cache == null || cache.Length != expected ||
                current.EffectsData.Any(d => d.Data == null || d.Data.Length != 1)) return false;
            // Only the missing array is reconstructed. Keep the stack object,
            // signature, lifetime and every already populated record intact.
            // Deep-copy defaults so compilation cannot mutate shared templates.
            var restored = new StatusData.EffectData[expected];
            for (int n = 0; n < restored.Length; n++) restored[n].Data = (string[])current.EffectsData[n].Data.Clone();
            incoming.EffectsData = restored;
            return true;
        }
    }
}
