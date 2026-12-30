using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class LocalCoopOwnership
    {
        const string WaterId = "com.outward.urbanvibes.waterreslotting";
        const string ViewerId = "gymmed.outward_enchantments_viewer";
        static readonly int waterTypeCount = Enum.GetValues(typeof(WaterType)).Length;
        static FieldInfo viewerItem;
        static MethodInfo viewerInstance;
        static MethodInfo viewerSections;
        static MethodInfo createSection;
        static bool viewerClearsEmpty;
        [ThreadStatic] static Character tooltipViewer;

        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            InstallPlugin(WaterId, "94686a33e4c78b7f372b495c8cbb0ee964971f434c5ca875d84face1f3433a23", InstallWater, log);
            InstallPlugin(ViewerId, "6bb2a0085e1e83ecfb53ec4da142aa2f6daeea84da76ed16cb2cae1595f95b61", InstallViewer, log);
            bool tooltips = InstallPlugin("com.ehaugw.crusaderclass", "dc4f1dedbc77f5dbb6a72c855e5af5510e2c68516d2d58c1cebaece9c20243cb",
                (a, h) => InstallTooltips(a, h, "Crusader", "BlessedDeterminationSpell", "ChannelDivinitySpell", "Judgement"), log);
            tooltips |= InstallPlugin("com.ehaugw.juggernautclass", "348fd6f3c910239796e0a85d0b9a7c6ef78646c3a7e355fda76eaa99d9830fae",
                (a, h) => InstallTooltips(a, h, "Juggernaut", "HordeBreakerSpell", "RuthlessSpell", "UnyieldingSpell", "VengefulSpell", "WarCrySpell"), log);
            if (tooltips)
            {
                var scope = new Harmony("Outwardz.AetherialEndeavorsFixes.TooltipPlayer");
                scope.Patch(AccessTools.DeclaredMethod(typeof(ItemDetailsDisplay), "GetTemporaryDesc"),
                    prefix: Hook("RememberViewer"), finalizer: Hook("RestoreViewer"));
            }
        }

        internal static bool InstallPlugin(string guid, string hash, Action<Assembly, Harmony> install, ManualLogSource log)
        {
            return InstallPlugin(guid, hash, install, log, null);
        }

        internal static bool InstallPlugin(string guid, string hash, Action<Assembly, Harmony> install, ManualLogSource log, string feature)
        {
            BepInEx.PluginInfo plugin;
            if (!Chainloader.PluginInfos.TryGetValue(guid, out plugin) || !plugin.Instance) return false;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.LocalCoop." + guid + (feature == null ? "" : "." + feature));
            try
            {
                string actual = RuntimeFiles.Identity(plugin);
                if (guid == ViewerId && string.Equals(actual, ViewerDescriptions.Viewer201, StringComparison.OrdinalIgnoreCase))
                    ViewerDescriptions.Install(plugin.Instance.GetType().Assembly, log);
                else if (!string.Equals(actual, hash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Unsupported installed DLL.");
                install(plugin.Instance.GetType().Assembly, harmony);
                log.LogInfo("Local co-op repair ready for " + guid + (feature == null ? "" : " (" + feature + ")") + ".");
                return true;
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Local co-op repair inactive for " + guid + (feature == null ? "" : " (" + feature + ")") + ": " + ex.Message);
                return false;
            }
        }

        static HarmonyMethod Hook(string name) { return new HarmonyMethod(typeof(LocalCoopOwnership), name); }

        static void InstallWater(Assembly assembly, Harmony harmony)
        {
            var original = AccessTools.DeclaredMethod(assembly.GetType("WaterReslotting.WaterReslotting", true), "ReslotWaterContainer");
            harmony.Patch(original, prefix: Hook("UseOwnerInstead"));
            foreach (var name in new[] { "OnUse", "Empty", "Fill" })
                harmony.Patch(AccessTools.DeclaredMethod(typeof(WaterContainer), name), postfix: Hook("ReslotWaterOwner"));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Item), "UpdateParentChange", new[] { typeof(bool) }),
                prefix: Hook("CaptureWaterOwner"), postfix: Hook("ReslotAfterTransfer"));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(CharacterManager), "OnAllPlayersDoneLoading"), postfix: Hook("ReslotLocalPlayers"));
        }

        static bool UseOwnerInstead() { return false; }
        static void ReslotWaterOwner(WaterContainer __instance) { if (__instance) Reslot(__instance.OwnerCharacter); }
        static void CaptureWaterOwner(Item __instance, out Character __state)
        {
            __state = __instance is WaterContainer ? __instance.OwnerCharacter : null;
        }
        static void ReslotAfterTransfer(Item __instance, bool _updateNewParent, Character __state)
        {
            if (!_updateNewParent || !(__instance is WaterContainer) || __instance.IsPendingDestroy) return;
            var owner = __instance.OwnerCharacter;
            // The item is registered with its destination container only after this method.
            Reslot(owner);
            if (__state != owner) Reslot(__state);
        }
        static void ReslotLocalPlayers()
        {
            if (!SplitScreenManager.Instance) return;
            foreach (var p in SplitScreenManager.Instance.LocalPlayers) Reslot(p.AssignedCharacter);
        }

        static void Reslot(Character character)
        {
            if (!character || !character.IsLocalPlayer || !character.Inventory || !character.QuickSlotMngr) return;
            var slots = character.QuickSlotMngr;
            var inventory = character.Inventory;
            for (int i = 0; i < slots.QuickSlotCount; i++)
            {
                var slot = slots.GetQuickSlot(i);
                var current = slot == null ? null : slot.ActiveItem as WaterContainer;
                if (!current) continue;
                var water = current.ContainedWater;
                if (current.OwnerCharacter == character && current.RemainingUse > 0 &&
                    water != WaterType.Fresh && water != WaterType.Salt && water != WaterType.Rancid) continue;
                WaterContainer best = null;
                int score = 0;
                FindWater(inventory.Pouch, character, ref best, ref score);
                if (inventory.EquippedBag) FindWater(inventory.EquippedBag.Container, character, ref best, ref score);
                if (best && best != current) slots.SetQuickSlot(i, best, true);
                break;
            }
        }

        static void FindWater(ItemContainer container, Character owner, ref WaterContainer best, ref int score)
        {
            if (!container) return;
            foreach (var item in container.GetItemOfType<WaterContainer>())
            {
                if (!item || item.OwnerCharacter != owner || item.IsEmpty) continue;
                int rating = (waterTypeCount - (int)item.ContainedWater) * 10 + item.RemainingUse;
                if (rating <= score) continue;
                best = item;
                score = rating;
            }
        }

        static void InstallViewer(Assembly assembly, Harmony harmony)
        {
            var manager = assembly.GetType("OutwardEnchantmentsViewer.Managers.ItemDisplayManager", true);
            viewerItem = AccessTools.DeclaredField(typeof(ItemDetailsDisplay), "itemDisplay");
            viewerInstance = AccessTools.PropertyGetter(manager, "Instance");
            viewerSections = AccessTools.PropertyGetter(manager, "DictionaryDisplaySections");
            createSection = AccessTools.DeclaredMethod(manager, "TryCreateSection");
            var plugin = assembly.GetType("OutwardEnchantmentsViewer.OutwardEnchantmentsViewer", true);
            var refresh = plugin.GetNestedType("ItemDetailsDisplay_RefreshDetailsPatch", BindingFlags.Public)
                ?? assembly.GetType("OutwardEnchantmentsViewer.Patches.ItemDetailsDisplay.Patch_ItemDetailsDisplay_RefreshDetails", true);
            viewerClearsEmpty = refresh.Name == "Patch_ItemDetailsDisplay_RefreshDetails";
            if (viewerItem == null || viewerInstance == null || viewerSections == null || createSection == null)
                throw new MissingMemberException("Viewer panel API changed.");
            harmony.Patch(AccessTools.DeclaredMethod(typeof(ItemDetailsDisplay), "RefreshDetails"), prefix: Hook("EnsureViewerPanel"));
            harmony.Patch(AccessTools.DeclaredMethod(refresh, "Postfix"), prefix: Hook("AllowViewerDetails"));
        }

        static bool AllowViewerDetails(ItemDetailsDisplay __instance)
        {
            if (!__instance || !__instance.LocalCharacter) return false;
            var item = (ItemDisplay)viewerItem.GetValue(__instance);
            // Viewer 2 also handles empty panels to hide any stale stat rows.
            if (!viewerClearsEmpty && (!item || !item.RefItem)) return false;
            var manager = viewerInstance.Invoke(null, null);
            return ((IDictionary)viewerSections.Invoke(manager, null)).Contains(__instance);
        }

        static void EnsureViewerPanel(ItemDetailsDisplay __instance)
        {
            if (!__instance || !__instance.LocalCharacter || !__instance.HasInfo) return;
            var manager = viewerInstance.Invoke(null, null);
            var sections = (IDictionary)viewerSections.Invoke(manager, null);
            if (sections.Contains(__instance)) return;
            var content = __instance.transform.Find("ItemDetails/Stats/Scroll View/Viewport/Content");
            if (!content || !content.Find("Separator")) return;
            var description = content.Find("Description/lblDescription");
            if (!description || !description.GetComponent<UnityEngine.UI.Text>()) return;

            // A cloned player UI can contain the other panel's generated nodes but has no dictionary entry.
            foreach (string name in new[] { "gymmed-Separator", "gymmed-Description", "gymmed-Disabled-Description", "gymmed-Row", "gymmed-EnchantmentStats" })
            {
                var old = content.Find(name);
                if (!old) continue;
                old.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(old.gameObject);
            }
            createSection.Invoke(manager, new object[] { __instance });
        }

        static void RememberViewer(ItemDetailsDisplay __instance, out Character __state)
        {
            __state = tooltipViewer;
            tooltipViewer = __instance.LocalCharacter;
        }
        static void RestoreViewer(Character __state) { tooltipViewer = __state; }

        static void InstallTooltips(Assembly assembly, Harmony harmony, string ns, params string[] classes)
        {
            foreach (string name in classes)
            {
                var type = assembly.GetType(ns + "." + name, true);
                var description = type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)
                    .SelectMany(child => child.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                    .Single(m => m.Name.StartsWith("<Init>") && m.ReturnType == typeof(void) &&
                        m.GetParameters().Select(p => p.ParameterType).SequenceEqual(new[] { typeof(Item), typeof(string).MakeByRefType() }));
                harmony.Patch(description, transpiler: Hook("UseTooltipViewer"));
            }
        }

        static IEnumerable<CodeInstruction> UseTooltipViewer(IEnumerable<CodeInstruction> code, MethodBase __originalMethod)
        {
            var firstLocal = AccessTools.DeclaredMethod(typeof(CharacterManager), "GetFirstLocalCharacter");
            var characterUid = AccessTools.PropertyGetter(typeof(Character), "UID");
            int replacements = 0;
            foreach (var instruction in code)
            {
                if (instruction.Calls(firstLocal))
                {
                    var item = new CodeInstruction(__originalMethod.IsStatic ? OpCodes.Ldarg_0 : OpCodes.Ldarg_1);
                    item.labels.AddRange(instruction.labels);
                    item.blocks.AddRange(instruction.blocks);
                    instruction.labels.Clear();
                    instruction.blocks.Clear();
                    yield return item;
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.DeclaredMethod(typeof(LocalCoopOwnership), "DescriptionCharacter");
                    replacements++;
                }
                if (instruction.Calls(characterUid))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.DeclaredMethod(typeof(LocalCoopOwnership), "DescriptionUid");
                }
                var method = instruction.operand as MethodInfo;
                if (method != null && method.Name == "get_Item" && method.DeclaringType.IsGenericType &&
                    method.DeclaringType.GetGenericTypeDefinition() == typeof(Dictionary<,>) &&
                    method.DeclaringType.GetGenericArguments()[0] == typeof(string) && method.ReturnType.IsEnum)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.DeclaredMethod(typeof(LocalCoopOwnership), "FactionOrNone").MakeGenericMethod(method.ReturnType);
                }
                yield return instruction;
            }
            if (replacements == 0) throw new InvalidOperationException("Player lookup changed in " + __originalMethod.Name);
        }

        static Character DescriptionCharacter(CharacterManager manager, Item item)
        {
            if (tooltipViewer && tooltipViewer.IsLocalPlayer) return tooltipViewer;
            if (item && item.OwnerCharacter && item.OwnerCharacter.IsLocalPlayer) return item.OwnerCharacter;
            return manager ? manager.GetFirstLocalCharacter() : null;
        }
        static UID DescriptionUid(Character character) { return character ? character.UID : default(UID); }
        static T FactionOrNone<T>(Dictionary<string, T> factions, string uid)
        {
            T faction;
            return factions != null && uid != null && factions.TryGetValue(uid, out faction) ? faction : NoFaction<T>.Value;
        }

        static class NoFaction<T>
        {
            internal static readonly T Value = (T)Enum.Parse(typeof(T), "None");
        }
    }
}
