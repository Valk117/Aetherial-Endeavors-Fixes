using System;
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
    internal static class LeylineRuneCompatibility
    {
        const int Fal = 8100240;
        const string SupportOwner = "GarstigeHobbitse-Supportive_Rune_Sage_EN";
        static readonly string[] Names = { "Ley Lines Blessing", "LeyLinesHeir" };
        static Type skillType;
        static FieldInfo target, newId, owner, effects;
        static MethodInfo serializer, apply;
        static object append;
        static string donorXml;
        static ManualLogSource log;
        static string Hash(string path)
        {
            using (var s = File.OpenRead(path)) using (var h = SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
        }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            string donor = Path.Combine(plugins, SupportOwner + "/SideLoader/Items/8100240_Rune_ Fal/8100240_Rune_ Fal.xml");
            string other = Path.Combine(plugins, "stormcancer-Classfixes_Part_2/SideLoader/Items/8100240_Rune_ Fal/8100240_Rune_ Fal.xml");
            if (!File.Exists(donor) || !File.Exists(other)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.LeylineRune");
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed) ||
                    Hash(donor) != "332850a2d4d82f2c9140760d1264b9505c0c6743f9236e6e38a03917b3441394" ||
                    Hash(other) != "7257735f09a27a707cd0c79e8fc437dd4687d9773719ad48674ebf012612f3f8")
                    throw new InvalidOperationException("Unsupported Supportive Rune Sage or Classfixes Fal definition.");
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null || Hash(side.Location) != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052")
                    throw new InvalidOperationException("Unsupported SideLoader build.");
                skillType = side.GetType("SideLoader.SL_AttackSkill", true);
                var item = side.GetType("SideLoader.SL_Item", true);
                var group = side.GetType("SideLoader.SL_EffectTransform", true);
                var behavior = side.GetType("SideLoader.EditBehaviours", true);
                target = item.GetField("Target_ItemID"); newId = item.GetField("New_ItemID");
                owner = item.GetField("SLPackName"); effects = item.GetField("EffectTransforms");
                serializer = side.GetType("SideLoader.Serializer", true).GetMethod("GetXmlSerializer", new[] { typeof(Type) });
                apply = group.GetMethod("ApplyToTransform", new[] { typeof(Transform), behavior });
                var late = item.GetMethod("OnLateApply", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, new[] { typeof(object[]) }, null);
                if (target == null || target.FieldType != typeof(int) || newId == null || newId.FieldType != typeof(int) ||
                    owner == null || owner.FieldType != typeof(string) || effects == null || effects.FieldType != group.MakeArrayType() ||
                    serializer == null || apply == null || apply.ReturnType != typeof(Transform) || late == null || late.ReturnType != typeof(void))
                    throw new InvalidOperationException("Rune loader API differs from the verified build.");
                append = Enum.Parse(behavior, "NONE");
                if (Convert.ToInt32(append) != 0) throw new InvalidOperationException("Unexpected append behavior.");
                donorXml = File.ReadAllText(donor); log = logger;
                // Do not initialize SideLoader's custom-type serializer during Awake.
                // Its type inventory must include plugins loaded later in startup.
                harmony.Patch(late, postfix: new HarmonyMethod(typeof(LeylineRuneCompatibility), "AfterTemplate"));
                logger.LogInfo("Ley Lines Blessing compatibility ready: retain the two support combo groups alongside Classfixes Fal.");
            }
            catch (Exception ex)
            {
                donorXml = null; harmony.UnpatchSelf();
                logger.LogWarning("Ley Lines Blessing compatibility inactive; original rune definitions retained. " + ex);
            }
        }
        static object[] ReadGroups()
        {
            var xml = (XmlSerializer)serializer.Invoke(null, new object[] { skillType });
            object donor;
            using (var reader = XmlReader.Create(new StringReader(donorXml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                donor = xml.Deserialize(reader);
            if (donor == null || donor.GetType() != skillType || (int)target.GetValue(donor) != Fal || (int)newId.GetValue(donor) != Fal)
                throw new InvalidOperationException("Unexpected Fal donor template.");
            var all = ((Array)effects.GetValue(donor)).Cast<object>().ToArray();
            return Names.Select(n => all.Single(g => (string)g.GetType().GetField("TransformName").GetValue(g) == n)).ToArray();
        }
        static Transform[] Children(Transform t, string name)
        {
            return Enumerable.Range(0, t.childCount).Select(t.GetChild).Where(c => c.name == name).ToArray();
        }
        internal static bool Restore(object template, Item item)
        {
            if (donorXml == null || template == null || template.GetType() != skillType || !item || item.ItemID != Fal ||
                (int)target.GetValue(template) != Fal || (int)newId.GetValue(template) != Fal) return false;
            string pack = (string)owner.GetValue(template);
            if (pack != SupportOwner && pack != "classfixesmos") return false;
            var old = Names.Select(n => Children(item.transform, n)).ToArray();
            if (old.Any(g => g.Length > 1)) throw new InvalidOperationException("Ambiguous existing support groups; no groups replaced.");
            if (old.All(g => g.Length == 1)) return false;
            var groups = ReadGroups();
            try
            {
                for (int i = 0; i < Names.Length; i++)
                {
                    if (old[i].Length != 0) continue;
                    var fresh = (Transform)apply.Invoke(groups[i], new object[] { item.transform, append });
                    if (!fresh || fresh.parent != item.transform || fresh.name != Names[i] || Children(item.transform, Names[i]).Length != 1)
                        throw new InvalidOperationException("Support group creation failed.");
                }
            }
            catch
            {
                for (int i = 0; i < Names.Length; i++)
                    foreach (var fresh in Children(item.transform, Names[i]).Where(c => !old[i].Contains(c)))
                        UnityEngine.Object.DestroyImmediate(fresh.gameObject);
                throw;
            }
            return true;
        }
        static void AfterTemplate(object __instance, object[] __0)
        {
            if (__0 == null || __0.Length == 0) return;
            try { if (Restore(__instance, __0[0] as Item)) log.LogInfo("Restored Ley Lines Blessing and Heir groups after Classfixes Fal; existing rune effects retained."); }
            catch (Exception ex) { log.LogError("Ley Lines Blessing compatibility failed; pre-existing groups retained. " + ex); }
        }
    }
}
