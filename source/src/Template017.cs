using System;using System.IO;using System.Collections.Generic;using System.Reflection;using System.Security.Cryptography;
namespace AetherialInjected
{
 public static class Loader017
 {
  static readonly Dictionary<string,UnityEngine.AssetBundle> shared=new Dictionary<string,UnityEngine.AssetBundle>();
  static readonly FieldInfo statuses=typeof(ResourcesPrefabManager).GetField("STATUSEFFECT_PREFABS",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
  static bool championsSeen;
  public static UnityEngine.AssetBundle Bundle(SideLoader.SLPack pack,string folder,string name)
  {
   if(pack.Name=="Champions of Elatt")championsSeen=true;
   if((pack.Name!="Champions of Elatt"&&pack.Name!="johbenji-npcweapons")||(name!="ghost"&&name!="thermalspear"))return pack.LoadAssetBundle(folder,name);
   string path=Path.Combine(folder,name),hash=null;
   if(File.Exists(path))using(var stream=File.OpenRead(path))using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
   if(!KnownBundle(name,hash))return pack.LoadAssetBundle(folder,name);
   UnityEngine.AssetBundle bundle;
   if(shared.TryGetValue(hash,out bundle)&&bundle){SideLoader.SL.Log("Aetherial Endeavors: reusing verified shared bundle "+name+" for "+pack.Name);return bundle;}
   bundle=pack.LoadAssetBundle(folder,name);if(bundle)shared[hash]=bundle;return bundle;
  }
  public static bool KnownBundle(string name,string hash)
  {return name=="ghost"&&hash=="c9189887f984487195ac19d13072d4853dec4f04629a99e1397327347be30233"||name=="thermalspear"&&hash=="2ab9c62fe026fb19f32ff7352421b818aae72c864c6ce3d059700e8c0e74dde3";}
  public static StatusEffect Probe(ResourcesPrefabManager manager,string name)
  {
   // Dependency solving asks whether a template exists yet. A missing entry is
   // expected here; actual effect setup still uses the game's error-reporting API.
   var map=statuses==null?null:statuses.GetValue(null) as Dictionary<string,StatusEffect>;
   if(manager==null||map==null)return manager.GetStatusEffectPrefab(name);
   StatusEffect effect;return map.TryGetValue(name,out effect)?effect:null;
  }
  public static bool DivineTag(string name,out Tag tag)
  {
   tag=Tag.None;
   if(name!="Divine"||!championsSeen||!TagSourceManager.Instance||TagSourceManager.Instance.DbTags==null)return false;
   foreach(var existing in TagSourceManager.Instance.DbTags)if(existing.TagName==name){tag=existing;return true;}
   var root=TagSourceManager.TagRoot;if(!root.IsSet)return false;
   var parent=typeof(Tag).GetField("m_parentUID",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
   if(parent==null||parent.FieldType!=typeof(UID))return false;
   object created=new Tag("Outwardz.AetherialEndeavors.Divine",name);parent.SetValue(created,root.UID);tag=(Tag)created;
   TagSourceManager.Instance.DbTags.Add(tag);TagSourceManager.Instance.RefreshTags(true);
   SideLoader.SL.Log("Aetherial Endeavors: registered Champions of Elatt's missing Divine tag.");return true;
  }
 }
}
namespace UnityEngine {public class Object {public static implicit operator bool(Object x){return x!=null;}}public class AssetBundle:Object {}}
public class StatusEffect:UnityEngine.Object {}
public class ResourcesPrefabManager {public StatusEffect GetStatusEffectPrefab(string name){return null;}}
public struct UID {}
public struct Tag {public static Tag None;public string TagName;public UID UID{get{return new UID();}}public bool IsSet{get{return true;}}public Tag(string id,string name){TagName=name;}}
public class TagSourceManager:UnityEngine.Object {public static TagSourceManager Instance;public static Tag TagRoot{get{return Tag.None;}}public List<Tag> DbTags{get{return null;}}public void RefreshTags(bool value){}}
namespace SideLoader {public class SLPack {public string Name{get{return null;}}public UnityEngine.AssetBundle LoadAssetBundle(string folder,string name){return null;}}public static class SL {public static void Log(string text){}}}
