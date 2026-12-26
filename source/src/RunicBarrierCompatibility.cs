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
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class RunicBarrierCompatibility
    {
        const int Shim = 8100220;
        static Type skillType;
        static FieldInfo target, newId, owner, effects;
        static MethodInfo getSerializer, applyGroup;
        static object none;
        static Func<bool> packsLoaded;
        static string definition;
        static ManualLogSource log;
        static readonly HashSet<string> reported = new HashSet<string>();

        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        static IEnumerable<string> Definitions(string directory)
        {
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) yield break;
            foreach (var file in Directory.GetFiles(directory, "8100220*.xml"))
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0) yield return file;
            foreach (var child in Directory.GetDirectories(directory))
            {
                if (child.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) || child.EndsWith(".old", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var file in Definitions(child)) yield return file;
            }
        }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            Harmony harmony = null;
            try
            {
                var barrier = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "RunicBarrier");
                if (barrier == null) { logger.LogInfo("Runic Barrier compatibility inactive: Runic Barrier is not installed."); return; }
                string pluginHash = Hash(barrier.Location);
                if (!RunicBarrierKnown.SupportedPlugin(pluginHash) || !DonorSceneFixes.SupportedGame(managed))
                    throw new InvalidOperationException("Unsupported Runic Barrier or game build.");
                var definitionHashes = RunicBarrierKnown.DefinitionHashesFor(pluginHash);
                var inputs = new string[definitionHashes.Length];
                foreach (var file in Definitions(plugins))
                {
                    int index = Array.IndexOf(definitionHashes, Hash(file));
                    if (index < 0) continue;
                    if (inputs[index] != null) throw new InvalidOperationException("Duplicate supported Shim definition.");
                    inputs[index] = File.ReadAllText(file);
                }
                if (inputs.Any(x => x == null))
                    throw new InvalidOperationException("The supported Runic Barrier, Classfixes Part 2 and Supportive Rune Sage definitions are not all present.");
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null || Hash(side.Location) != MendicantsKnown.SideLoaderHash)
                    throw new InvalidOperationException("Unsupported SideLoader build.");
                skillType = side.GetType("SideLoader.SL_AttackSkill", true);
                var itemType = side.GetType("SideLoader.SL_Item", true);
                var groupType = side.GetType("SideLoader.SL_EffectTransform", true);
                var behaviorType = side.GetType("SideLoader.EditBehaviours", true);
                target = itemType.GetField("Target_ItemID"); newId = itemType.GetField("New_ItemID");
                owner = itemType.GetField("SLPackName"); effects = itemType.GetField("EffectTransforms");
                getSerializer = side.GetType("SideLoader.Serializer", true).GetMethod("GetXmlSerializer", new[] { typeof(Type) });
                applyGroup = groupType.GetMethod("ApplyToTransform", new[] { typeof(Transform), behaviorType });
                var lateApply = itemType.GetMethod("OnLateApply", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, new[] { typeof(object[]) }, null);
                if (target == null || target.FieldType != typeof(int) || newId == null || newId.FieldType != typeof(int) ||
                    owner == null || owner.FieldType != typeof(string) || effects == null || effects.FieldType != groupType.MakeArrayType() ||
                    getSerializer == null || applyGroup == null || applyGroup.ReturnType != typeof(Transform) || lateApply == null || lateApply.ReturnType != typeof(void))
                    throw new InvalidOperationException("SideLoader rune effect API differs from the tested build.");
                none = Enum.Parse(behaviorType, "NONE");
                if (Convert.ToInt32(none) != 0) throw new InvalidOperationException("Unexpected SideLoader append behavior.");
                var loaded = side.GetType("SideLoader.SL", true).GetProperty("PacksLoaded", BindingFlags.Static | BindingFlags.Public);
                if (loaded == null || loaded.PropertyType != typeof(bool) || loaded.GetGetMethod() == null)
                    throw new InvalidOperationException("SideLoader pack readiness API differs from the tested build.");
                packsLoaded = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), loaded.GetGetMethod());
                definition = inputs[0]; log = logger;
                // SideLoader caches serializers using the custom types available
                // on their first use. Other plugin assemblies can load after this
                // Awake, so validate the fingerprinted XML without requesting a
                // serializer. ReadGroup runs only after a native template applies.
                ValidateDefinition(definition);
                harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.RunicBarrier");
                harmony.Patch(lateApply, postfix: new HarmonyMethod(typeof(RunicBarrierCompatibility).GetMethod("AfterTemplate", BindingFlags.NonPublic | BindingFlags.Static)));
                foreach (string name in new[] { "RunicBarrier.VFXTrim", "RunicBarrier.VFXMap" })
                {
                    var type = barrier.GetType(name, false);
                    if (type == null && name == "RunicBarrier.VFXMap") continue;
                    var trim = type == null ? null : type.GetMethod("TryOnce", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                    if (trim == null || trim.ReturnType != typeof(void) || trim.GetParameters().Length != 0)
                        throw new InvalidOperationException("Runic Barrier visual setup differs from the tested build.");
                    harmony.Patch(trim, prefix: new HarmonyMethod(typeof(RunicBarrierCompatibility).GetMethod("VisualsReady", BindingFlags.NonPublic | BindingFlags.Static)));
                }
                logger.LogInfo("Runic Barrier compatibility ready: refresh the ward after supported Shim templates; other rune effects and costs are retained.");
                logger.LogInfo("Runic Barrier visual setup waits for SideLoader packs; startup does not look up unregistered ward statuses.");
            }
            catch (Exception ex)
            {
                definition = null;
                packsLoaded = null;
                if (harmony != null)
                    try { harmony.UnpatchSelf(); }
                    catch (Exception cleanup) { logger.LogWarning("Runic Barrier hook cleanup failed: " + cleanup); }
                logger.LogWarning("Runic Barrier compatibility could not start; original mod behavior retained. " + ex);
            }
        }
        static bool VisualsReady() { return packsLoaded != null && packsLoaded(); }
        static object ReadGroup()
        {
            var serializer = (XmlSerializer)getSerializer.Invoke(null, new object[] { skillType });
            object donor;
            using (var reader = XmlReader.Create(new StringReader(definition), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                donor = serializer.Deserialize(reader);
            var groups = donor == null ? null : effects.GetValue(donor) as Array;
            if (donor == null || donor.GetType() != skillType || (int)target.GetValue(donor) != Shim || (int)newId.GetValue(donor) != Shim || groups == null || groups.Length != 1)
                throw new InvalidOperationException("Unexpected Runic Barrier donor template.");
            object group = groups.GetValue(0);
            if (group == null || (string)group.GetType().GetField("TransformName").GetValue(group) != "RunicBarrier")
                throw new InvalidOperationException("Unexpected Runic Barrier effect group.");
            return group;
        }
        static Transform[] OwnedGroups(Transform parent)
        {
            var groups = new List<Transform>();
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                if (child && child.name == "RunicBarrier") groups.Add(child);
            }
            return groups.ToArray();
        }
        // A postfix lets each native template finish, including Destroy. The
        // ward is then appended once using its unchanged nested effect behavior.
        static void AfterTemplate(object __instance, object[] __0)
        {
            if (definition == null || __instance == null || __instance.GetType() != skillType || __0 == null || __0.Length == 0) return;
            try
            {
                if ((int)target.GetValue(__instance) != Shim || (int)newId.GetValue(__instance) != Shim) return;
                string pack = (string)owner.GetValue(__instance);
                if (!RunicBarrierKnown.Owners.Contains(pack)) return;
                var item = __0[0] as Item;
                if (!item || item.ItemID != Shim) return;
                object group = ReadGroup();
                Transform parent = item.transform;
                RunicBarrierEffects.Refresh(() => OwnedGroups(parent), () =>
                {
                    var fresh = (Transform)applyGroup.Invoke(group, new object[] { parent, none });
                    if (!fresh) throw new InvalidOperationException("Runic Barrier effect group creation failed.");
                    return fresh;
                }, old => UnityEngine.Object.DestroyImmediate(old.gameObject));
                if (reported.Add(pack))
                {
                    log.LogInfo("Runic Barrier effect group retained after Shim from " + pack + "; base and amplified raise/dismiss actions preserved.");
                    if (reported.Count == RunicBarrierKnown.Owners.Length)
                        log.LogInfo("All three supported Shim templates now retain one Runic Barrier group.");
                }
            }
            catch (Exception ex) { log.LogError("Runic Barrier effect refresh failed; existing effect groups retained where possible. " + ex); }
        }
        internal static void ValidateDefinition(string xml)
        {
            var document = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                document.Load(reader);
            var root = document.DocumentElement;
            if (root == null || root.Name != "SL_AttackSkill" || root.NamespaceURI.Length != 0)
                throw new InvalidOperationException("Unexpected Runic Barrier donor template.");
            foreach (string field in new[] { "Target_ItemID", "New_ItemID" })
            {
                var values = root.SelectNodes(field);
                int id;
                if (values.Count != 1 || !int.TryParse(values[0].InnerText, out id) || id != Shim)
                    throw new InvalidOperationException("Unexpected Runic Barrier donor item ID.");
            }
            var groups = root.SelectNodes("EffectTransforms/SL_EffectTransform");
            if (root.SelectNodes("EffectTransforms").Count != 1 || groups.Count != 1 ||
                groups[0].SelectNodes("TransformName").Count != 1 || groups[0].SelectSingleNode("TransformName").InnerText != "RunicBarrier")
                throw new InvalidOperationException("Unexpected Runic Barrier effect group.");
        }
    }
}
