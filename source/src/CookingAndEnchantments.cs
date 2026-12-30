using System;
using System.Collections.Generic;
using AetherialContracts;
using SideLoader = AetherialContracts.SideLoader;

namespace AetherialInjected
{
    internal static class Chef015
    {
        public static bool Texture(Dictionary<string,AetherialContracts.UnityEngine.Texture2D> original, string name, out AetherialContracts.UnityEngine.Texture2D texture, SideLoader.SL_SkillTree tree)
        {
            if (original.TryGetValue(name, out texture)) return true;
            if (tree.UID != "CalderaChefSkilltree-blackrose" || name != "tex_men_treeLogoChef" || tree.SLPackName != "Blackrose-Blackrose_Cooking_Master") return false;
            var pack=SideLoader.SL.GetSLPack("stormcancer-Cooking_Master");
            return pack!=null && pack.Texture2D!=null && pack.Texture2D.TryGetValue(name,out texture);
        }
    }
    internal static class Viewer015
    {
        public static string StatusName(AddStatusEffect effect)
        {
            if (!effect) return Missing("missing effect");
            var random=effect as AddStatusEffectRandom;
            if (random)
            {
                var statuses=random.Statuses;
                if (statuses==null || statuses.Length==0) return Missing("missing random statuses");
                if (random.ForceID>=0)
                    return random.ForceID<statuses.Length && statuses[random.ForceID] ? statuses[random.ForceID].StatusName : Missing("invalid forced status");
                string names="";
                foreach(var status in statuses)
                {
                    if (names.Length>0) names+=", ";
                    names+=status ? status.StatusName : Missing("missing random status reference");
                }
                return statuses.Length==1 ? names : "one of: "+names;
            }
            return effect.Status ? effect.Status.StatusName : Missing("missing status reference");
        }
        static string Missing(string reason)
        {
            SideLoader.SL.LogWarning("Aetherial Endeavors: enchantment description has "+reason+". Its gameplay effect was not changed.");
            return "["+reason+"]";
        }
        public static string Error(Exception error, Equipment item, Enchantment enchantment)
        {
            return "item="+(item ? item.ItemID.ToString() : "missing")+", enchantment="+(enchantment ? enchantment.name : "missing")+": "+error;
        }
    }
}
