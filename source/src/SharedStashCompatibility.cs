using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.Events;

namespace AetherialEndeavorsFixes
{
    internal static class SharedStashCompatibility
    {
        private const string LegacyPlugin = "com.sinai.sharedstashes";
        private const string LegacyHash = "daaa7ab45046a6c3dbccc98f214d11a6d21ca0c7b266e3bd2569ba01541a79ea";
        private const string PatchId = "Outwardz.AetherialEndeavorsFixes.SharedStash";

        internal static void Install(string managed, ManualLogSource log)
        {
            BepInEx.PluginInfo plugin;
            Chainloader.PluginInfos.TryGetValue(LegacyPlugin, out plugin);
            if (plugin == null && !Chainloader.PluginInfos.ContainsKey("Akiroth.HostOnlyStash")) return;
            var harmony = new Harmony(PatchId);
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed)) return;
                var move = new[] { typeof(ItemContainer) };
                var quantity = new[] { typeof(int), typeof(ItemContainer) };
                foreach (var type in new[] { typeof(ItemDisplay), typeof(ItemGroupDisplay) })
                {
                    Patch(harmony, type, "TryTakeItem", Type.EmptyTypes, "CheckTake",
                        type == typeof(ItemGroupDisplay) ? "BindMoveDialog" : null);
                    Patch(harmony, type, "TryMoveTo", move, "CheckMove", "BindMoveDialog");
                    Patch(harmony, type, "OnConfirmMoveStackTo", quantity, "CheckStackMove");
                }
                Patch(harmony, typeof(ItemGroupDisplay), "TryMoveTo", new[] { typeof(ItemContainer), typeof(int) }, "CheckMove");
                Patch(harmony, typeof(ItemGroupDisplay), "OnConfirmTakeItems", new[] { typeof(int) }, "CheckTake");
                Patch(harmony, typeof(CharacterInventory), "TakeAllContent", new[] { typeof(ItemContainer), typeof(bool) }, "CheckTakeAll");
                Patch(harmony, typeof(ItemContainer), "TryMoveCurrency", new[] { typeof(ICurrencyHolder), typeof(int) }, "CheckCurrency");
                harmony.Patch(AccessTools.DeclaredMethod(typeof(ItemContainer), "UpdateVersion"),
                    postfix: new HarmonyMethod(typeof(SharedStashCompatibility), "PublishStashVersion"));
                RemoveClassicCallback(plugin, log);
                log.LogInfo("Shared stash refresh and transfer validation ready.");
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Shared Stashes compatibility could not start. " + error);
            }
        }

        private static void RemoveClassicCallback(BepInEx.PluginInfo plugin, ManualLogSource log)
        {
            if (plugin == null || !plugin.Instance) return;
            using (var stream = File.OpenRead(plugin.Location))
            using (var sha = SHA256.Create())
                if (!BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").Equals(LegacyHash, StringComparison.OrdinalIgnoreCase))
                    return;

            var callback = AccessTools.DeclaredMethod(plugin.Instance.GetType(), "SL_OnGameplayResumedAfterLoading");
            var sideLoader = AccessTools.TypeByName("SideLoader.SL");
            var resume = sideLoader == null ? null : sideLoader.GetEvent("OnGameplayResumedAfterLoading");
            if (callback == null || resume == null)
                throw new InvalidOperationException("The legacy Shared Stashes callback could not be located.");

            // Definitive Edition already persists one stash in the host character
            // save. The Classic Edition callback rewrites separate area saves.
            resume.RemoveEventHandler(null, Delegate.CreateDelegate(resume.EventHandlerType, callback));
            log.LogInfo("Shared Stashes 1.0 compatibility ready: using the native Definitive Edition stash.");
        }

        private static void Patch(Harmony harmony, Type type, string target, Type[] args, string prefix, string transpiler = null)
        {
            var method = AccessTools.DeclaredMethod(type, target, args);
            if (method == null) throw new MissingMethodException(type.FullName, target);
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(SharedStashCompatibility), prefix),
                transpiler: transpiler == null ? null : new HarmonyMethod(typeof(SharedStashCompatibility), transpiler));
        }

        private static bool CheckTake(ItemDisplay __instance)
        {
            return CanMove(__instance, null);
        }

        private static bool CheckMove(ItemDisplay __instance, ItemContainer __0)
        {
            return CanMove(__instance, __0);
        }

        private static bool CheckStackMove(ItemDisplay __instance, ItemContainer __1)
        {
            return CanMove(__instance, __1);
        }

        private static bool CheckTakeAll(ItemContainer _container, ref bool __result)
        {
            if (!IsHostStash(_container) || _container.GetContainedItems().All(item => StillIn(item, _container))) return true;
            __result = false;
            return false;
        }

        private static bool CheckCurrency(ItemContainer __instance, ICurrencyHolder _from, int _quantity, ref bool __result)
        {
            if (!IsHostStash(__instance) && !IsHostStash(_from as ItemContainer)) return true;
            if (_from != null && !ReferenceEquals(_from, __instance) && _quantity >= 0 && _quantity <= _from.ContainedSilver)
                return true;
            __result = false;
            return false;
        }

        private static void PublishStashVersion(ItemContainer __instance, ref int ___m_changeVersion)
        {
            // Close edits can miss the native throttled version update. Open
            // panels compare this version and refresh on their next update.
            if (IsHostStash(__instance)) unchecked { ___m_changeVersion++; }
        }

        private static bool IsHostStash(ItemContainer container)
        {
            if (!container || container.SpecialType != ItemContainer.SpecialContainerTypes.Stash ||
                PhotonNetwork.isNonMasterClientInRoom || !CharacterManager.Instance) return false;
            // The stash is linked to the CharacterInventory, but its native
            // Item.OwnerCharacter is unset in a locally hosted game.
            var host = CharacterManager.Instance.GetWorldHostCharacter();
            return host && host.Stash == container;
        }

        private static bool StillIn(Item item, ItemContainer source)
        {
            return item && !item.IsPendingDestroy && !item.IsBeingTaken && item.transform.parent == source.transform;
        }

        private static bool CanMove(ItemDisplay display, ItemContainer target)
        {
            var stash = OpenSharedStash(display);
            if (!stash) return true;
            var list = display.ParentDisplay as ContainerDisplay;
            var source = list ? list.ReferencedContainer : null;
            if (source != stash && target != stash) return true;

            // The transform changes immediately. The container list can
            // still reference the previous owner until its next update.
            if (!source || source == target || (source != stash && source.OwnerCharacter != display.LocalCharacter))
                return false;
            var group = display as ItemGroupDisplay;
            return group ? group.GrouppedItems.Count > 0 && group.GrouppedItems.All(item => StillIn(item, source))
                : StillIn(display.RefItem, source);
        }

        private static ItemContainer OpenSharedStash(ItemDisplay display)
        {
            var player = display.LocalCharacter;
            if (!player || !player.IsLocalPlayer || !player.CharacterUI ||
                !player.CharacterUI.GetIsMenuDisplayed(CharacterUI.MenuScreens.Stash) ||
                PhotonNetwork.isNonMasterClientInRoom || !CharacterManager.Instance) return null;

            var host = CharacterManager.Instance.GetWorldHostCharacter();
            return host && player.CharacterUI.StashPanel.Stash == host.Stash ? host.Stash : null;
        }

        private static IEnumerable<CodeInstruction> BindMoveDialog(IEnumerable<CodeInstruction> instructions)
        {
            var show = AccessTools.DeclaredMethod(typeof(SliderMessagePanel), "Show",
                new[] { typeof(string), typeof(int), typeof(int), typeof(float), typeof(UnityAction<int>), typeof(UnityAction) });
            var replacement = AccessTools.DeclaredMethod(typeof(SharedStashCompatibility), "ShowMoveDialog");
            int matches = 0;
            foreach (var instruction in instructions)
            {
                if (!instruction.Calls(show))
                {
                    yield return instruction;
                    continue;
                }
                matches++;
                var loadDisplay = new CodeInstruction(OpCodes.Ldarg_0);
                loadDisplay.labels.AddRange(instruction.labels);
                loadDisplay.blocks.AddRange(instruction.blocks);
                yield return loadDisplay;
                yield return new CodeInstruction(OpCodes.Call, replacement);
            }
            if (matches != 1) throw new InvalidOperationException("Unexpected native stash move dialog.");
        }

        private static void ShowMoveDialog(SliderMessagePanel panel, string text, int min, int max, float start,
            UnityAction<int> accept, UnityAction cancel, ItemDisplay display)
        {
            var stash = OpenSharedStash(display);
            var item = display.RefItem;
            if (!stash || !item)
            {
                panel.Show(text, min, max, start, accept, cancel);
                return;
            }
            // A row can be reassigned while the other player's menu stays open.
            var parent = item.transform.parent;
            var group = display as ItemGroupDisplay;
            var originalGroup = group ? new HashSet<Item>(group.GrouppedItems) : null;
            panel.Show(text, min, max, start, qty =>
            {
                if (display && item && display.RefItem == item &&
                    item.transform.parent == parent && OpenSharedStash(display) == stash &&
                    (!group || (group.GrouppedItems.Count == originalGroup.Count &&
                        group.GrouppedItems.All(originalGroup.Contains))))
                    accept(qty);
            }, cancel);
        }
    }
}
