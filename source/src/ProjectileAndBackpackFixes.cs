using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class ProjectileAndBackpackFixes
    {
        static readonly Guid GameBuild = new Guid("b490486e-4e30-4f09-a4d3-4194c17394ea");

        internal static void Install(ManualLogSource log)
        {
            if (typeof(Bag).Module.ModuleVersionId != GameBuild) return;

            var projectile = new Harmony("Outwardz.AetherialEndeavorsFixes.ReportedProjectileEffects");
            try
            {
                var register = AccessTools.DeclaredMethod(typeof(EffectSynchronizer), "RegisterEffect",
                    new[] { typeof(Effect), typeof(EffectActivationStack) });
                projectile.Patch(register, prefix: new HarmonyMethod(typeof(ProjectileAndBackpackFixes), "RestoreHitCategory"));
                log.LogInfo("Projectile effect repair ready for Troglodyte hex and elemental decay impacts.");
            }
            catch (Exception error)
            {
                projectile.UnpatchSelf();
                log.LogWarning("Projectile effect repair could not start. " + error);
            }

            var backpack = new Harmony("Outwardz.AetherialEndeavorsFixes.BackpackPickup");
            try
            {
                var update = AccessTools.DeclaredMethod(typeof(Bag), "UpdateParentChange", new[] { typeof(bool) });
                backpack.Patch(update, transpiler: new HarmonyMethod(typeof(ProjectileAndBackpackFixes), "GuardPickupNotification"));
                log.LogInfo("Backpack pickup repair ready for ownerless bags rejected by inventory.");
            }
            catch (Exception error)
            {
                backpack.UnpatchSelf();
                log.LogWarning("Backpack pickup repair could not start. " + error);
            }
        }

        static void RestoreHitCategory(EffectSynchronizer __instance, Effect __0)
        {
            var projectile = __instance as Projectile;
            if (!projectile || !__0 || __0.OverrideEffectCategory != EffectSynchronizer.EffectCategories.None)
                return;

            // The reported groups otherwise fail native registration, which disables their effects.
            string group = __0.name;
            if (group != "hittingturret" && group != "Dmg PRJ 2") return;

            string name = projectile.name;
            const string clone = "(Clone)";
            while (name.EndsWith(clone, StringComparison.Ordinal))
                name = name.Substring(0, name.Length - clone.Length).TrimEnd();

            bool isTroglodyteHex = name == "TrogHexProjectile" && group == "hittingturret";
            bool isElementalDecay = name == "ElementalBuffProjDecay" && group == "Dmg PRJ 2";
            string effect = __0.GetType().Name;
            if ((isTroglodyteHex || isElementalDecay) &&
                (effect == "PunctualDamage" || effect == "PunctualDamageAoE" ||
                 effect == "AddStatusEffect" || (isElementalDecay && effect == "AddAbsorbHealth")))
                __0.OverrideEffectCategory = EffectSynchronizer.EffectCategories.Hit;
        }

        static IEnumerable<CodeInstruction> GuardPickupNotification(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var ui = AccessTools.Field(typeof(Character), "CharacterUI");
            var owner = AccessTools.Field(typeof(Item), "m_ownerCharacter");
            var getOwnerUi = AccessTools.DeclaredMethod(typeof(ProjectileAndBackpackFixes), "GetOwnerUi");
            var reads = code.Where(instruction => instruction.opcode == OpCodes.Ldfld && Equals(instruction.operand, ui)).ToArray();
            if (reads.Length != 2 || reads.Any(read =>
            {
                int index = code.IndexOf(read);
                return index == 0 || code[index - 1].opcode != OpCodes.Ldfld || !Equals(code[index - 1].operand, owner);
            }))
                throw new InvalidOperationException("Unexpected backpack rejection notification.");

            foreach (var read in reads)
            {
                read.opcode = OpCodes.Call;
                read.operand = getOwnerUi;
            }
            return code;
        }

        static CharacterUI GetOwnerUi(Character owner)
        {
            return owner ? owner.CharacterUI : null;
        }
    }
}
