using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Xml;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AetherialEndeavorsFixes
{
    internal static class PlateauCompatibility
    {
        static ManualLogSource log;
        static bool onPlateau;
        static bool warnedEmitter;

        internal static void Install(string managed, ManualLogSource logger)
        {
            log = logger;
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            InstallPart("LanternPreview", h => {
                var mod = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "ModifAmorphic.Outward.Transmorphic");
                if (mod == null) return false;
                using (var stream = File.OpenRead(mod.Location))
                using (var sha = SHA256.Create())
                    if (BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() !=
                        "9e90798c31b31e8481d56d6eaaa8f0f148c09e76522796442520df3164be55ef")
                        throw new InvalidOperationException("Unknown Transmorphic build.");
                h.Patch(AccessTools.Method(typeof(ChangeLanternColor), "ApplyVisualEffect", new[] { typeof(Equipment) }),
                    prefix: Hook("PreviewOwner"));
                return true;
            });
            InstallPart("PlateauProgress", h => {
                var stateMachine = typeof(ItemManager).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)
                    .Single(t => t.Name.StartsWith("<UpdateItems>", StringComparison.Ordinal));
                h.Patch(AccessTools.Method(stateMachine, "MoveNext"), transpiler: Hook("RecordProgress"));
                SceneManager.activeSceneChanged += SceneChanged;
                onPlateau = SceneManagerHelper.ActiveSceneName == "AntiqueField";
                return true;
            });
            InstallPart("MonsoonSword", h => {
                BepInEx.PluginInfo mod;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("com.ehaugw.crusaderclass", out mod)) return false;
                using (var stream = File.OpenRead(mod.Location))
                using (var sha = SHA256.Create())
                    if (BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() !=
                        "dc4f1dedbc77f5dbb6a72c855e5af5510e2c68516d2d58c1cebaece9c20243cb")
                        throw new InvalidOperationException("Unknown Crusader build.");
                h.Patch(AccessTools.Method(typeof(EnvironmentSave), "ApplyData", new[] { typeof(double) }),
                    transpiler: Hook("FilterAtLoad"));
                return true;
            });
            InstallPart("EquipmentEmission", h => {
                h.Patch(AccessTools.Method(typeof(ItemVisual), "SetLinkedItem", new[] { typeof(Item) }), postfix: Hook("Linked"));
                h.Patch(AccessTools.Method(typeof(StatusEffect), "PlayVFX", Type.EmptyTypes), prefix: Hook("StatusFX"));
                return true;
            });
        }

        static HarmonyMethod Hook(string name) { return new HarmonyMethod(typeof(PlateauCompatibility), name); }
        static void InstallPart(string name, Func<Harmony, bool> install)
        {
            var h = new Harmony("Outwardz.AetherialEndeavorsFixes." + name);
            try { if (install(h)) log.LogInfo(name + " compatibility ready."); }
            catch (Exception ex)
            {
                try { h.UnpatchSelf(); } catch { }
                log.LogWarning(name + " compatibility inactive. " + ex);
            }
        }

        // Transmorphic creates a child enchantment before StartInit and AddEnchantment.
        // Pass this preview's own equipment to this call only. Never set m_equipment on a prefab.
        static void PreviewOwner(ChangeLanternColor __instance, ref Equipment __0)
        {
            if (__0 || !__instance) return;
            var preview = __instance.GetComponentInParent<Equipment>();
            if (preview && preview.ItemID <= -1303100000 && preview.hideFlags == HideFlags.HideAndDontSave &&
                preview.ActiveEnchantments.Contains(__instance.GetComponentInParent<Enchantment>()))
                __0 = preview;
        }

        static void SceneChanged(Scene previous, Scene current) { onPlateau = current.name == "AntiqueField"; }
        static bool OnPlateau() { return onPlateau; }

        // The stock watchdog measures from the start of the whole collection. Refresh it
        // only at a real budget yield inside the loop, never from Update or a timer.
        static IEnumerable<CodeInstruction> RecordProgress(IEnumerable<CodeInstruction> instructions,
                                                            MethodBase __originalMethod, ILGenerator generator)
        {
            var code = instructions.ToList();
            var state = AccessTools.Field(__originalMethod.DeclaringType, "<>1__state");
            var manager = AccessTools.Field(__originalMethod.DeclaringType, "<>4__this");
            var timestamp = AccessTools.Field(typeof(ItemManager), "m_lastCoroutineUpdateTime");
            int found = -1;
            for (int i = 1; i + 2 < code.Count; ++i)
                if (code[i].opcode == OpCodes.Stfld && Equals(code[i].operand, state) &&
                    code[i-1].opcode == OpCodes.Ldc_I4_1 && code[i+1].opcode == OpCodes.Ldc_I4_1 &&
                    code[i+2].opcode == OpCodes.Ret)
                {
                    if (found != -1) throw new InvalidOperationException("Multiple partial item yields.");
                    found = i;
                }
            if (found < 0 || manager == null || timestamp == null) throw new InvalidOperationException("Item yield changed.");
            var skip = generator.DefineLabel();
            code[found+1].labels.Add(skip);
            code.InsertRange(found+1, new[] {
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PlateauCompatibility), "OnPlateau")),
                new CodeInstruction(OpCodes.Brfalse, skip),
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldfld, manager),
                new CodeInstruction(OpCodes.Call, AccessTools.PropertyGetter(typeof(Time), "time")),
                new CodeInstruction(OpCodes.Stfld, timestamp)
            });
            return code;
        }

        // Crusader 5.3.13 constructs Rafael with a new UID and generates all three
        // pieces on each visit. Old environment gear cannot attach to the new UID.
        // Supply a filtered copy to this particular LoadItems call only. Do not
        // edit save objects or intercept the global cleanup, player or stash paths.
        static IEnumerable<CodeInstruction> FilterAtLoad(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var field = AccessTools.Field(typeof(EnvironmentSave), "ItemList");
            var load = AccessTools.Method(typeof(ItemManager), "LoadItems", new[] {typeof(List<BasicSaveData>), typeof(bool)});
            var ix = Enumerable.Range(0, code.Count - 2).Single(i =>
                code[i].opcode == OpCodes.Ldfld && Equals(code[i].operand, field) &&
                code[i+1].opcode == OpCodes.Ldc_I4_1 && code[i+2].Calls(load));
            code.InsertRange(ix + 1, new[] {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PlateauCompatibility), "ForLoad"))
            });
            return code;
        }
        static bool Rafael(CharacterSaveData c)
        {
            if (c == null || string.IsNullOrEmpty(c.UID) || c.UID.Length != 22 || c.Health <= 0 || c.IsAiActive ||
                (c.Position - new Vector3(76.6395f, -4.9488f, 213.0735f)).sqrMagnitude > .25f) return false;
            var v = c.VisualData;
            return v != null && v.Gender == Character.Gender.Male && v.SkinIndex == 2 && v.HeadVariationIndex == 1 &&
                v.HairStyleIndex == 6 && v.HairColorIndex == 3;
        }
        static List<BasicSaveData> ForLoad(List<BasicSaveData> records, EnvironmentSave area)
        {
            if (area == null || area.AreaName != "Monsoon" || records == null || area.CharList == null ||
                !PhotonNetwork.offlineMode || !CharacterManager.Instance) return records;
            try
            {
                var matches = area.CharList.Where(Rafael).ToArray();
                if (matches.Length != 1) return records;
                var uid = matches[0].UID;
                if (CharacterManager.Instance.GetCharacter(uid)) return records;
                var hierarchy = "2" + uid;
                var kit = new HashSet<string> { "3100060", "3100062", "2000030" };
                var excluded = new HashSet<BasicSaveData>();
                var itemIds = new HashSet<string>();
                foreach (var record in records)
                {
                    if (record == null || string.IsNullOrEmpty(record.SyncData) ||
                        !record.SyncData.Contains(uid)) continue;
                    var xml = new XmlDocument { XmlResolver = null };
                    using (var r = XmlReader.Create(new StringReader(record.SyncData), new XmlReaderSettings {
                        DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) xml.Load(r);
                    var root = xml.DocumentElement;
                    if (root == null || root.Name != "Item" || root["Hierarchy"].InnerText != hierarchy ||
                        root["UID"].InnerText != (record.m_saveIdentifier as string) ||
                        !itemIds.Add(root["UID"].InnerText) || !kit.Remove(root["ID"].InnerText)) return records;
                    // Only stock, unmodified equipment with no extra state.
                    foreach (XmlNode node in root.ChildNodes)
                        switch (node.Name)
                        {
                            case "ID": case "UID": case "Hierarchy": case "Durability": case "AquireTime":
                            case "IsNew": case "PreviousContainerUID": break;
                            default: return records;
                        }
                    excluded.Add(record);
                }
                if (kit.Count != 0 || excluded.Count != 3) return records;
                var filtered = records.Where(record => !excluded.Contains(record)).ToList();
                log.LogInfo("Monsoon: skipped Rafael's previous three-piece NPC loadout. Crusader supplies the current set.");
                return filtered;
            }
            catch (Exception ex)
            {
                log.LogWarning("Monsoon equipment left unchanged. " + ex.Message);
                return records;
            }
        }

        static void Linked(ItemVisual __instance, Item __0)
        {
            if (__0 is Equipment && __instance && __instance.gameObject.scene.IsValid()) CheckEmitters(__instance.transform);
        }
        static void StatusFX(Transform ___m_fxTrans)
        {
            if (___m_fxTrans && ___m_fxTrans.gameObject.scene.IsValid()) CheckEmitters(___m_fxTrans);
        }
        // A readable triangle emitter whose triangles all collapse has valid points
        // but no face to sample. Keep its mesh and use those points. Never rewrite
        // a shared mesh, rebind a healthy emitter or change authored prefab assets.
        static void CheckEmitters(Transform root)
        {
            try
            {
                foreach (var emitter in root.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (!emitter) continue;
                    var shape = emitter.shape;
                    if (!shape.enabled || shape.meshShapeType != ParticleSystemMeshShapeType.Triangle) continue;
                    Mesh mesh;
                    if (shape.shapeType == ParticleSystemShapeType.Mesh) mesh = shape.mesh;
                    else if (shape.shapeType == ParticleSystemShapeType.MeshRenderer && shape.meshRenderer)
                    {
                        var filter = shape.meshRenderer.GetComponent<MeshFilter>();
                        mesh = filter ? filter.sharedMesh : null;
                    }
                    else continue; // Skinning and unreadable assets cannot be judged from rest geometry.
                    if (!HasOnlyCollapsedFaces(mesh)) continue;
                    shape.meshShapeType = ParticleSystemMeshShapeType.Vertex;
                }
            }
            catch (Exception ex)
            {
                if (!warnedEmitter) { warnedEmitter = true; log.LogWarning("Particle mesh check incomplete. " + ex.Message); }
            }
        }
        static bool HasOnlyCollapsedFaces(Mesh mesh)
        {
            if (!mesh || !mesh.isReadable || mesh.vertexCount == 0 || mesh.vertexCount > 16384 || mesh.subMeshCount != 1 ||
                mesh.GetTopology(0) != MeshTopology.Triangles || mesh.GetIndexCount(0) > 98304) return false;
            var vertices = mesh.vertices;
            var indices = mesh.triangles;
            for (int i = 0; i+2 < indices.Length; i += 3)
            {
                var a = vertices[indices[i]];
                if (Vector3.Cross(vertices[indices[i+1]] - a, vertices[indices[i+2]] - a).sqrMagnitude != 0f)
                    return false;
            }
            return true;
        }
    }
}
