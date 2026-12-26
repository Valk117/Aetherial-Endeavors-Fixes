using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Serialization;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class MendicantsCompatibility
    {
        static ManualLogSource log;
        static Type skillType;
        static MethodInfo getSerializer;
        static FieldInfo target, pack;
        static FieldInfo[] fields;
        static string merged;
        static bool costRoutingReady;
        internal static bool MergedJinxReady { get { return costRoutingReady && merged != null; } }
        static readonly HashSet<string> reported = new HashSet<string>();
        static readonly string[] owners = { "Dsze-Mendicants", "johbenji-npcweapons", "classfixesmes" };

        static string Hash(string path)
        {
            using (var f = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        }
        static IEnumerable<string> Definitions(string directory)
        {
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) yield break;
            foreach (var f in Directory.GetFiles(directory, "8201000_Jinx.xml"))
                if ((File.GetAttributes(f) & FileAttributes.ReparsePoint) == 0) yield return f;
            foreach (var child in Directory.GetDirectories(directory))
            {
                if (child.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) || child.EndsWith(".old", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var f in Definitions(child)) yield return f;
            }
        }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            log = logger;
            Harmony harmony = null;
            try
            {
                var inputs = new string[3];
                foreach (var path in Definitions(plugins))
                {
                    int i = Array.IndexOf(MendicantsKnown.JinxHashes, Hash(path));
                    if (i < 0) continue;
                    if (inputs[i] != null) { logger.LogWarning("Mendicants Jinx compatibility inactive: duplicate supported definitions."); return; }
                    inputs[i] = File.ReadAllText(path);
                }
                if (inputs.Any(s => s == null)) { logger.LogInfo("Mendicants Jinx compatibility inactive: the supported Mendicants, NPC Weapons and Classfixes Part 3 definitions are not all installed."); return; }
                if (!DonorSceneFixes.SupportedGame(managed)) { logger.LogWarning("Mendicants Jinx compatibility inactive: unsupported game build."); return; }
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null || Hash(side.Location) != MendicantsKnown.SideLoaderHash)
                { logger.LogWarning("Mendicants Jinx compatibility inactive: unsupported SideLoader build."); return; }
                merged = MendicantsJinxMerge.Build(inputs[0], inputs[1], inputs[2]);
                skillType = side.GetType("SideLoader.SL_AttackSkill", true);
                var itemType = side.GetType("SideLoader.SL_Item", true);
                target = itemType.GetField("Target_ItemID"); pack = itemType.GetField("SLPackName");
                getSerializer = side.GetType("SideLoader.Serializer", true).GetMethod("GetXmlSerializer", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(Type) }, null);
                var method = itemType.GetMethod("ApplyActualTemplate", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                if (method == null || method.ReturnType != typeof(void) || target == null || target.FieldType != typeof(int) || pack == null || pack.FieldType != typeof(string) || getSerializer == null)
                    throw new InvalidOperationException("SideLoader template API differs from the tested build.");
                fields = skillType.GetFields(BindingFlags.Public | BindingFlags.Instance)
                    .Where(f => !f.IsInitOnly && !f.IsNotSerialized && !f.IsDefined(typeof(XmlIgnoreAttribute), true) && f.Name != "SLPackName" && f.Name != "SubfolderName").ToArray();
                foreach (var name in new[] { "Target_ItemID", "New_ItemID", "EffectBehaviour", "EffectTransforms", "Cooldown", "ManaCost" })
                    if (!fields.Any(f => f.Name == name)) throw new InvalidOperationException("Required template field missing: " + name);
                var costMethod = typeof(ReduceStatusLevel).GetMethod("ActivateLocally", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly, null, new[] { typeof(Character), typeof(object[]) }, null);
                if (costMethod == null) throw new InvalidOperationException("Ki cost method differs from the tested build.");
                harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.MendicantsJinx");
                harmony.Patch(costMethod, prefix: new HarmonyMethod(typeof(MendicantsCompatibility).GetMethod("BeforeKiCost", BindingFlags.Static | BindingFlags.NonPublic)));
                harmony.Patch(method,
                    prefix: new HarmonyMethod(typeof(MendicantsCompatibility).GetMethod("BeforeTemplate", BindingFlags.Static | BindingFlags.NonPublic)));
                costRoutingReady = true;
                logger.LogInfo("Mendicants Jinx compatibility enabled; waiting for all three skill templates. In-game and co-op testing required.");
            }
            catch (Exception ex) { merged = null; costRoutingReady = false; if (harmony != null) harmony.UnpatchSelf(); logger.LogWarning("Mendicants Jinx compatibility could not start; other fixes remain active. " + ex); }
        }
        // Classfixes can apply Jinx's normal effects to its target. Charge the
        // caster's Ki rather than the target's, without moving the cast timing.
        static void BeforeKiCost(ReduceStatusLevel __instance, ref Character __0)
        {
            if (!costRoutingReady || !__instance || __instance.name != "NormalAetherialKiCost") return;
            __0 = __instance.OwnerCharacter;
        }
        // All three templates get an independent copy of the same combined definition.
        // Each uses Destroy, so applying or late-applying them in any order yields one
        // copy of each effect. The original SideLoader loading path always runs.
        static void BeforeTemplate(object __instance)
        {
            if (!costRoutingReady || merged == null || __instance == null || __instance.GetType() != skillType) return;
            object[] previous = null;
            try
            {
                if ((int)target.GetValue(__instance) != 8201000) return;
                string owner = (string)pack.GetValue(__instance);
                if (!owners.Contains(owner)) return;
                var serializer = (XmlSerializer)getSerializer.Invoke(null, new object[] { skillType });
                object donor;
                using (var reader = XmlReader.Create(new StringReader(merged), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                    donor = serializer.Deserialize(reader);
                if (donor == null || donor.GetType() != skillType) throw new InvalidOperationException("Unexpected merged template type.");
                var values = fields.Select(f => f.GetValue(donor)).ToArray();
                previous = fields.Select(f => f.GetValue(__instance)).ToArray();
                for (int i = 0; i < fields.Length; i++) fields[i].SetValue(__instance, values[i]);
                if (reported.Add(owner))
                {
                    log.LogInfo("Merged Jinx definition for " + owner + "; no additional base hex projectile added.");
                    if (reported.Count == owners.Length)
                        log.LogInfo("All three Jinx templates merged: Mendicants, NPC Weapons and Classfixes Part 3.");
                }
            }
            catch (Exception ex)
            {
                if (previous != null) for (int i = 0; i < fields.Length; i++) fields[i].SetValue(__instance, previous[i]);
                log.LogError("Mendicants Jinx merge failed; original template retained. " + ex);
            }
        }
    }
}
