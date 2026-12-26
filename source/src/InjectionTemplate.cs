// This assembly is a build-time IL template, read by Cecil, never loaded as a plugin.
// The declarations below Support are compile-only signatures. The injector binds
// each one to the real type references already present in SideLoader 3.8.4.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using NodeCanvas.Framework;
using SideLoader;
using UnityEngine;

namespace AetherialInjected
{
    public static class Support
    {
        static AssetBundle scrollBundle;
        public static string[] PackDirectories(string root)
        {
            string[] folders = Directory.GetDirectories(root);
            var result = new List<string>(folders);
            foreach (string folder in folders)
            {
                string nested = Path.Combine(folder, "FaceMakeover__Maha");
                string manifest = Path.Combine(nested, "SideLoader", "manifest.txt");
                // Only recognize the verified FaceMakeover layout; do not recurse
                // through arbitrary mod folders or activate disabled content.
                if (folder.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) ||
                    folder.EndsWith(".old", StringComparison.OrdinalIgnoreCase)) continue;
                if (!Directory.Exists(nested) || (File.GetAttributes(nested) & FileAttributes.ReparsePoint) != 0) continue;
                if (File.Exists(manifest) && File.ReadAllText(manifest).Trim() == "mahasmakeover") result.Add(nested);
            }
            return result.ToArray();
        }

        public static Connection ConnectTrainer(Graph graph, Node first, Node next, int a, int b, SL_SkillTree tree)
        {
            if (tree != null) return graph.ConnectNodes(first, next, a, b);
            // Preserve the greeting/directions, but remove the template's outgoing
            // training action when no skill tree exists (both Mages of Aurai Leos).
            first.outConnections.Clear();
            return null;
        }

        public static string PackFolderName(string folder)
        {
            string name = Path.GetFileName(folder);
            return name == "FaceMakeover__Maha" ? Path.Combine(Path.GetFileName(Path.GetDirectoryName(folder)), name) : name;
        }

        public static List<Texture2D> MaterialTextures(Dictionary<string,List<Texture2D>> textures, string material)
        {
            List<Texture2D> result;
            // A material can have properties.xml without replacement images.
            // Keep those material settings and leave its existing textures intact.
            return textures.TryGetValue(material, out result) ? result : new List<Texture2D>();
        }

        public static AssetBundle LoadScrollBundle(string path)
        {
            if (Path.GetFileName(path) != "scrollquiver") return AssetBundle.LoadFromFile(path);
            string hash;
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
                hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
            if (hash != "87b6c08f1d7fb341de3d7d861ee80c6747472ccbd6b115f3b650f52280995fc4") return AssetBundle.LoadFromFile(path);
            // Only identical, fingerprinted assets share a bundle. Different files
            // with the same name still follow Unity's normal loading behaviour.
            if (scrollBundle != null) return scrollBundle;
            scrollBundle = AssetBundle.LoadFromFile(path);
            return scrollBundle;
        }
    }
}

namespace SideLoader { public class SL_SkillTree {} }
namespace NodeCanvas.Framework
{
    public class Connection {}
    public class Node { public List<Connection> outConnections { get { return null; } } }
    public class Graph { public Connection ConnectNodes(Node first, Node next, int a, int b) { return null; } }
}
namespace UnityEngine
{
    public class Object
    {
        public static bool operator ==(Object a, Object b) { return ReferenceEquals(a,b); }
        public static bool operator !=(Object a, Object b) { return !ReferenceEquals(a,b); }
        public override bool Equals(object other) { return base.Equals(other); }
        public override int GetHashCode() { return base.GetHashCode(); }
    }
    public class AssetBundle : Object { public static AssetBundle LoadFromFile(string path) { return null; } }
    public class Texture2D : Object {}
}
