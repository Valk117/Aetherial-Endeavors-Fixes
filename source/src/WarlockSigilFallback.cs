using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class WarlockSigilFallback
    {
        static string icon;
        static ManualLogSource log;
        static Type treeType;
        static MethodInfo getPack;
        static Sprite fallback;
        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        internal static void Install(string plugins, string managed, ManualLogSource logger)
        {
            string root = Path.Combine(plugins, "Steadfasty-Warlock_Skill_Tree");
            string trainer = Path.Combine(root, "SideLoader/Characters/The 10th Watcher.xml");
            icon = Path.Combine(root, "icon.png");
            if (!File.Exists(trainer) || !File.Exists(icon)) return;
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.WarlockSigil");
            try
            {
                if (!DonorSceneFixes.SupportedGame(managed) || Hash(trainer) != "8c2b780389f0905c633c5dcb238a21ac6bd8460699ada974208e9ddb69a07edb" || Hash(icon) != "20c358284d329529491033c1715f8dd611949f50eacafb561e8d54d66ca56fed") throw new InvalidOperationException("Unsupported Warlock definition, icon or game.");
                var side = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a => a.GetName().Name == "SideLoader");
                if (side == null || Hash(side.Location) != "5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052") throw new InvalidOperationException("Unsupported SideLoader build.");
                treeType = side.GetType("SideLoader.SL_SkillTree", true);
                getPack = AccessTools.Method(side.GetType("SideLoader.SL", true), "GetSLPack", new[] { typeof(string) });
                if (getPack == null) throw new InvalidOperationException("Unsupported pack lookup.");
                log = logger;
                harmony.Patch(AccessTools.DeclaredMethod(treeType, "CreateSchool"), prefix: new HarmonyMethod(typeof(WarlockSigilFallback), "BeforeCreate"));
                logger.LogInfo("Warlock trainer icon fallback ready (author package artwork).");
            }
            catch (Exception ex) { harmony.UnpatchSelf(); logger.LogWarning("Warlock icon fallback inactive; original icon handling retained. " + ex); }
        }
        static object Get(object instance, string name) { return treeType.GetField(name).GetValue(instance); }
        internal static bool TryFallback(object tree)
        {
            if (tree == null || tree.GetType() != treeType || (string)Get(tree, "UID") != "Warlocktree" || (string)Get(tree, "Name") != "Warlock" || (string)Get(tree, "SigilIconName") != "WarlockIcon" || (Sprite)Get(tree, "Sigil")) return false;
            string packName = Get(tree, "SLPackName") as string;
            if (String.IsNullOrEmpty(packName)) return false;
            var pack = getPack.Invoke(null, new object[] { packName });
            if (pack == null) return false;
            var textures = pack.GetType().GetField("Texture2D").GetValue(pack) as Dictionary<string, Texture2D>;
            if (textures == null || textures.ContainsKey("WarlockIcon")) return false;
            if (!fallback)
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(icon), false)) { UnityEngine.Object.Destroy(texture); throw new InvalidOperationException("Verified package PNG could not be loaded."); }
                texture.name = "AEFWarlockPackageIcon"; texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
                fallback = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
                fallback.name = "AEFWarlockPackageSigil"; fallback.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }
            treeType.GetField("Sigil").SetValue(tree, fallback); return true;
        }
        static void BeforeCreate(object __instance)
        {
            try { if (TryFallback(__instance)) log.LogInfo("Warlock trainer: used the author's installed package icon for the missing tree sigil."); }
            catch (Exception ex) { log.LogWarning("Warlock tree differed from the verified definition; original icon handling retained. " + ex); }
        }
    }
}
