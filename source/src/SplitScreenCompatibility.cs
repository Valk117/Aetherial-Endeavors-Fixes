using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using NodeCanvas.DialogueTrees;
using NodeCanvas.Framework;

namespace AetherialEndeavorsFixes
{
    internal static class SplitScreenCompatibility
    {
        const string AimPlugin = "zenethian.holdtoaimbows";
        const string BankPlugin = "com.spencer4792.bankofaurai";
        const string AimHash = "d6cd2d6ef7408c69d9ce7fc4c77ed2310e327dc504f7dbf52a01f8d52e992e26";
        const string BankHash = "c66fed85b1eb3d64dab255c949cf4604de02e33bb64c619e11dac31c9bfb8c88";
        const string BankWithoutPlacementHash = "f3137ef623fad0d893cd52d6999fddf5f14aa50bd188278286ff68743094f924";
        const string UpgradedBankWithoutPlacementHash = "89782f63918feeacd93917d4f524781cc18268ec53d04b2bb6d48bfbc37d6398";
        static Dictionary<int, RewiredInputs> playerInputs;
        static string aimAction;
        static MethodInfo firstLocalBankCharacter;

        internal static void Install(string managed, ManualLogSource log)
        {
            if (!DonorSceneFixes.SupportedGame(managed)) return;
            InstallFor(AimPlugin, InstallAim, log, AimHash);
            InstallFor(BankPlugin, InstallBank, log, BankHash, BankWithoutPlacementHash, UpgradedBankWithoutPlacementHash);
        }

        static void InstallFor(string guid, Action<Assembly, Harmony> patch, ManualLogSource log, params string[] expectedHashes)
        {
            PluginInfo plugin;
            if (!Chainloader.PluginInfos.TryGetValue(guid, out plugin) || !plugin.Instance) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.SplitScreen." + guid);
            try
            {
                using (var file = File.OpenRead(plugin.Location))
                using (var sha = SHA256.Create())
                    if (!expectedHashes.Contains(BitConverter.ToString(sha.ComputeHash(file)).Replace("-", ""), StringComparer.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Unsupported installed DLL.");
                patch(plugin.Instance.GetType().Assembly, harmony);
                log.LogInfo("Local co-op compatibility ready for " + guid + ".");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Local co-op compatibility inactive for " + guid + ": " + ex.Message);
            }
        }

        static void InstallAim(Assembly assembly, Harmony harmony)
        {
            var aim = AccessTools.Method(typeof(ControlsInput), "Aim", new[] { typeof(int) });
            var update = AccessTools.Method(typeof(LocalCharacterControl), "UpdateWeapon");
            var plugin = assembly.GetType("HoldToAimBows.HoldToAimBows", true);
            var oldPrefix = AccessTools.Method(plugin.GetNestedType("ControlsInput_Aim", BindingFlags.NonPublic), "Patch");
            var oldPostfix = AccessTools.Method(plugin.GetNestedType("LocalCharacterControl_UpdateWeapon", BindingFlags.NonPublic), "Patch");
            if (!Harmony.GetPatchInfo(aim).Prefixes.Any(p => p.owner == AimPlugin && p.PatchMethod == oldPrefix) ||
                !Harmony.GetPatchInfo(update).Postfixes.Any(p => p.owner == AimPlugin && p.PatchMethod == oldPostfix))
                throw new InvalidOperationException("Original aim patches were not found.");

            // Keep the native input table, whose entries can change as players join or leave.
            playerInputs = (Dictionary<int, RewiredInputs>)AccessTools.Field(typeof(ControlsInput), "m_playerInputManager").GetValue(null);
            if (playerInputs == null) throw new InvalidOperationException("Native player input table is unavailable.");
            aimAction = ControlsInput.GetGameplayActionName(ControlsInput.GameplayActions.Aim);
            harmony.Patch(update, transpiler: new HarmonyMethod(typeof(SplitScreenCompatibility), "UseCharacterAim"));

            var original = new Harmony(AimPlugin);
            original.Unpatch(aim, oldPrefix);
            original.Unpatch(update, oldPostfix);
        }

        static IEnumerable<CodeInstruction> UseCharacterAim(IEnumerable<CodeInstruction> code)
        {
            var instructions = code.ToList();
            var aim = AccessTools.Method(typeof(ControlsInput), "Aim", new[] { typeof(int) });
            var call = instructions.Single(i => i.Calls(aim));
            var character = AccessTools.Field(typeof(LocalCharacterControl), "m_character");
            if (character == null || character.FieldType != typeof(Character))
                throw new InvalidOperationException("Native character field changed.");

            // Insert a character argument beside the native player ID.
            var loadThis = new CodeInstruction(OpCodes.Ldarg_0);
            loadThis.labels.AddRange(call.labels);
            loadThis.blocks.AddRange(call.blocks);
            call.labels.Clear();
            call.blocks.Clear();
            instructions.InsertRange(instructions.IndexOf(call), new[] { loadThis, new CodeInstruction(OpCodes.Ldfld, character) });
            call.operand = AccessTools.Method(typeof(SplitScreenCompatibility), "ShouldToggleAim");
            return instructions;
        }

        static bool ShouldToggleAim(int playerId, Character character)
        {
            if (!character || !character.CurrentWeapon || !character.CurrentWeapon.SpecialIsZoom || !character.CharacterCamera)
                return ControlsInput.Aim(playerId);

            RewiredInputs input;
            return playerInputs.TryGetValue(playerId, out input) && input && input.Initialized &&
                input.GetButton(aimAction) != character.CharacterCamera.InZoomMode;
        }

        static void InstallBank(Assembly assembly, Harmony harmony)
        {
            firstLocalBankCharacter = AccessTools.Method(assembly.GetType("BankOfAurai.BankDialogue", true), "LocalCharacter");
            if (firstLocalBankCharacter == null || firstLocalBankCharacter.ReturnType != typeof(Character))
                throw new InvalidOperationException("Bank character lookup changed.");

            foreach (string name in new[] { "RefreshVarsTask", "BankOpTask" })
            {
                var task = assembly.GetType("BankOfAurai." + name, true);
                harmony.Patch(AccessTools.DeclaredMethod(task, "OnExecute"),
                    transpiler: new HarmonyMethod(typeof(SplitScreenCompatibility), "UseBankCustomer"));
            }

            var talk = assembly.GetType("BankOfAurai.BankTalkInteraction", true);
            harmony.Patch(AccessTools.DeclaredMethod(talk, "OnActivate"),
                prefix: new HarmonyMethod(typeof(SplitScreenCompatibility), "AllowBankConversation"));
        }

        static IEnumerable<CodeInstruction> UseBankCustomer(IEnumerable<CodeInstruction> code)
        {
            var instructions = code.ToList();
            var call = instructions.Single(i => i.Calls(firstLocalBankCharacter));
            var loadTask = new CodeInstruction(OpCodes.Ldarg_0);
            loadTask.labels.AddRange(call.labels);
            loadTask.blocks.AddRange(call.blocks);
            call.labels.Clear();
            call.blocks.Clear();
            instructions.Insert(instructions.IndexOf(call), loadTask);
            call.operand = AccessTools.Method(typeof(SplitScreenCompatibility), "BankCustomer");
            return instructions;
        }

        static Character BankCustomer(Task task)
        {
            var customer = task.blackboard == null ? null : task.blackboard.GetValue<Character>("gInstigator");
            return customer && customer.IsLocalPlayer && customer.Inventory ? customer : null;
        }

        static bool AllowBankConversation(DialogueTreeController ___Controller, Character ___m_lastCharacter)
        {
            // The banker shares one graph. Avoid replacing its customer during an active conversation.
            var graph = ___Controller ? ___Controller.graph : null;
            return ___m_lastCharacter && ___m_lastCharacter.IsLocalPlayer && graph && !graph.isRunning && !graph.isPaused;
        }
    }
}
