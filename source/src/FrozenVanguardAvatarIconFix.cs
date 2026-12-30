using System;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class FrozenVanguardAvatarIconFix
    {
        const int AvatarOfIce = -19015;
        static PropertyInfo packName;
        static FieldInfo itemIcon;
        static Action<Item, Sprite, bool> setSpriteLink;
        static ManualLogSource log;

        internal static void Install(ManualLogSource logger)
        {
            var sideLoader = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "SideLoader");
            if (sideLoader == null) return;

            var pack = sideLoader.GetType("SideLoader.SLPack");
            var item = sideLoader.GetType("SideLoader.SL_Item");
            var visuals = sideLoader.GetType("SideLoader.CustomItemVisuals");
            if (pack == null || item == null || visuals == null) return;

            var applyIcons = AccessTools.DeclaredMethod(item, "ApplyIconsFromFolder", new[] { pack, typeof(string), typeof(Item) });
            var linkSprite = AccessTools.DeclaredMethod(visuals, "SetSpriteLink", new[] { typeof(Item), typeof(Sprite), typeof(bool) });
            packName = pack.GetProperty("Name");
            itemIcon = AccessTools.DeclaredField(typeof(Item), "m_itemIcon");
            if (applyIcons == null || linkSprite == null || packName == null || itemIcon == null) return;

            try
            {
                setSpriteLink = (Action<Item, Sprite, bool>)Delegate.CreateDelegate(typeof(Action<Item, Sprite, bool>), linkSprite);
                log = logger;
                var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.FrozenVanguardAvatarIcon");
                harmony.Patch(applyIcons, postfix: new HarmonyMethod(typeof(FrozenVanguardAvatarIconFix), "AfterApplyIcons"));
            }
            catch (Exception error)
            {
                logger.LogWarning("Frozen Vanguard trainer icon repair could not be installed. " + error);
            }
        }

        static void AfterApplyIcons(object __0, Item __2)
        {
            var skill = __2 as Skill;
            if (!skill || skill.ItemID != AvatarOfIce || !Equals(packName.GetValue(__0, null), "FrostWarrior")) return;

            // The ItemIcon getter can reenter SideLoader's lazy visual setup here.
            var inventoryIcon = (Sprite)itemIcon.GetValue(skill);
            if (!inventoryIcon || inventoryIcon.name != "icon" || skill.SkillTreeIcon == inventoryIcon) return;

            setSpriteLink(skill, inventoryIcon, true);
            log.LogInfo("Frozen Vanguard: matched Avatar of Ice's trainer icon to its inventory icon.");
        }
    }
}
