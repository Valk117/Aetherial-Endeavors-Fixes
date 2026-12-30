// These declarations describe only the member signatures used by the local
// compatibility methods. They avoid loading the game or its mods while BepInEx
// discovers patchers. InMemoryHelpers binds the calls to the actual game and
// plugin references. These internal stand-ins never run or enter the target.
using System.Collections.Generic;

#pragma warning disable 0649 // Contract fields are read on the actual game objects, never assigned here.

namespace AetherialContracts
{
    internal class StatusEffect : UnityEngine.Object { public string StatusName { get { return null; } } }
    internal class AddStatusEffect : UnityEngine.Object { public StatusEffect Status; }
    internal class AddStatusEffectRandom : AddStatusEffect { public StatusEffect[] Statuses; public int ForceID; }
    internal class Item : UnityEngine.Object { public int ItemID; }
    internal class Equipment : Item { }
    internal class Enchantment : UnityEngine.Object { }
    internal class ResourcesPrefabManager { public StatusEffect GetStatusEffectPrefab(string name) { return null; } }
    internal struct UID { public string m_value; }
    internal struct Tag
    {
        public static Tag None;
        public string TagName;
        public UID UID { get { return new UID(); } }
        public bool IsSet { get { return true; } }
        public Tag(string id, string name) { TagName = name; }
    }
    internal class TagSourceManager : UnityEngine.Object
    {
        public static TagSourceManager Instance;
        public static Tag TagRoot { get { return Tag.None; } }
        public List<Tag> DbTags { get { return null; } }
        public void RefreshTags(bool value) { }
    }
}

namespace AetherialContracts.SideLoader
{
    internal class SL_StatusEffect { }
    internal class SL_Item { }
    internal class SL_SkillTree { public string UID, SLPackName; }
    internal class SLPack
    {
        public string Name { get { return null; } }
        public string[] GetFiles(string path, string extension) { return null; }
        public UnityEngine.AssetBundle LoadAssetBundle(string folder, string name) { return null; }
        public Dictionary<string, UnityEngine.Texture2D> Texture2D;
    }
    internal static class SL
    {
        public static SLPack GetSLPack(string name) { return null; }
        public static void Log(string text) { }
        public static void LogWarning(string message) { }
    }
}

namespace AetherialContracts.NodeCanvas.Framework
{
    internal class Graph { public Connection ConnectNodes(Node first, Node next, int a, int b) { return null; } }
    internal class Node { public List<Connection> outConnections { get { return null; } } }
    internal class Connection
    {
        public Node sourceNode { get { return null; } }
        public Node targetNode { get { return null; } }
    }
}

namespace AetherialContracts.UnityEngine
{
    internal class Object
    {
        public string name { get { return null; } }
        public static implicit operator bool(Object value) { return value != null; }
        public static bool operator ==(Object a, Object b) { return ReferenceEquals(a,b); }
        public static bool operator !=(Object a, Object b) { return !ReferenceEquals(a,b); }
        public override bool Equals(object other) { return base.Equals(other); }
        public override int GetHashCode() { return base.GetHashCode(); }
    }
    internal class AssetBundle : Object { public static AssetBundle LoadFromFile(string path) { return null; } }
    internal class Texture2D : Object { }
    internal struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public float sqrMagnitude { get { return 0; } }
        public static Vector3 zero { get { return new Vector3(); } }
        public static Vector3 one { get { return new Vector3(); } }
    }
    internal struct Quaternion { public static Quaternion identity { get { return new Quaternion(); } } }
    internal class GameObject : Object
    {
        public GameObject(string name) { }
        public int layer { get; set; }
        public Transform transform { get { return null; } }
        public T GetComponent<T>() { return default(T); }
        public T AddComponent<T>() { return default(T); }
    }
    internal class Transform : Object
    {
        public Transform Find(string name) { return null; }
        public void SetParent(Transform parent, bool worldPositionStays) { }
        public Vector3 localPosition { get; set; }
        public Vector3 localScale { get; set; }
        public Quaternion localRotation { get; set; }
    }
    internal class Collider : Object { public bool isTrigger { get; set; } public bool enabled { get; set; } }
    internal class CharacterController : Collider
    {
        public float height { get; set; }
        public float radius { get; set; }
        public Vector3 center { get; set; }
    }
    internal class CapsuleCollider : Collider
    {
        public int direction { get; set; }
        public float height { get; set; }
        public float radius { get; set; }
        public Vector3 center { get; set; }
    }
}
#pragma warning restore 0649
