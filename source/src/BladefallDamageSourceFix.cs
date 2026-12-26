using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;

namespace AetherialEndeavorsFixes
{
    internal static class BladefallDamageSourceFix
    {
        static Type templateType;
        static FieldInfo target, newId;
        static ManualLogSource log;
        static bool warned;
        static string Hash(string file)
        {
            using (var stream = File.OpenRead(file)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.BladefallDamageSource");
            harmony.UnpatchSelf();
            try
            {
                string file = Path.Combine(plugins, "SaintDE-DragonKnight/SideLoader/Items/-1008_Bladefall/-1008_Bladefall.xml");
                if (!File.Exists(file)) return;
                if (Hash(file) != "dca07df90bef5f618b452cd960716628d494044b58014994d9dde70363dc8e54" || !DonorSceneFixes.SupportedGame(managed))
                    throw new InvalidOperationException("Unsupported Bladefall definition or game build.");
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null || Hash(side.Location) != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052")
                    throw new InvalidOperationException("Unsupported SideLoader build.");
                templateType = side.GetType("SideLoader.SL_MeleeSkill", true);
                var itemType = side.GetType("SideLoader.SL_Item", true);
                target = itemType.GetField("Target_ItemID"); newId = itemType.GetField("New_ItemID");
                var lateApply = itemType.GetMethod("OnLateApply", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, new[] { typeof(object[]) }, null);
                if (target == null || target.FieldType != typeof(int) || newId == null || newId.FieldType != typeof(int) || lateApply == null)
                    throw new InvalidOperationException("Unexpected SideLoader melee template API.");
                log = logger;
                harmony.Patch(lateApply, postfix: new HarmonyMethod(typeof(BladefallDamageSourceFix), "AfterTemplate"));
                logger.LogInfo("Bladefall weapon damage source repair ready.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                logger.LogWarning("Bladefall damage source repair inactive; original template retained. " + ex);
            }
        }
        // Validate the whole known group before changing any component. Keep
        // native weapon, infusion and character-stat calculations responsible
        // for damage; only correct the erroneous off-hand-only source selector.
        internal static int TryRepair(Item skill)
        {
            if (!skill || skill.GetType() != typeof(MeleeSkill) || skill.ItemID != -1008) return -1;
            var shooters = skill.GetComponentsInChildren<ShootBlast>(true).Where(s => s.name == "NormalFire").ToArray();
            if (shooters.Length != 9 || shooters.Any(s => !s.BaseBlast)) return -1;
            var perBlast = shooters.Select(s => s.BaseBlast.GetComponentsInChildren<WeaponDamage>(true)).ToArray();
            if (perBlast.Any(a => a.Length != 1)) return -1;
            var effects = perBlast.Select(a => a[0]).Distinct().ToArray();
            if (effects.Length != 9 || effects.Any(e => e.OverrideDType != DamageType.Types.Fire || e.WeaponDamageMult != 1.2f || e.WeaponKnockbackMult != 1.4f || e.Knockback != 150f)) return -1;
            if (effects.All(e => !e.ForceOnlyLeftHand)) return 0;
            if (effects.Any(e => !e.ForceOnlyLeftHand)) return -1;
            foreach (var effect in effects) effect.ForceOnlyLeftHand = false;
            return effects.Length;
        }
        static void AfterTemplate(object __instance, object[] __0)
        {
            if (__instance == null || __instance.GetType() != templateType || __0 == null || __0.Length == 0 ||
                (int)target.GetValue(__instance) != 8100020 || (int)newId.GetValue(__instance) != -1008) return;
            var skill = __0[0] as Item;
            int changed = TryRepair(skill);
            if (changed > 0) log.LogInfo("Bladefall: corrected the weapon source on nine fire explosions.");
            else if (changed < 0 && !warned) { warned = true; log.LogWarning("Bladefall damage source shape differs from the verified template; no effects changed."); }
        }
    }
}
