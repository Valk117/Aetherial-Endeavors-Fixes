// Build-time IL templates. The injector binds these signatures to the game.
using System;using System.Collections.Generic;using System.IO;using System.Security.Cryptography;
namespace AetherialInjected
{
 public static class Loader016
 {
  public static string GameTypeName(Type type)
  {
   if(type.Assembly.GetName().Name=="TravelSpeed")
   {
    if(type.FullName=="TravelSpeed.Effects.TravelSpeedStatusEffect" && type.BaseType==typeof(SideLoader.SL_StatusEffect))return "StatusEffect";
    if(type.FullName=="TravelSpeed.Items.TravelPotion" && type.BaseType==typeof(SideLoader.SL_Item))return "Item";
   }
   return type.Name.Substring(3,type.Name.Length-3);
  }
  public static bool CrossbowTag(string name,out Tag tag)
  {
   tag=Tag.None;
   if(name!="Crossbow" || !TagSourceManager.Instance || TagSourceManager.Instance.DbTags==null)return false;
   foreach(var existing in TagSourceManager.Instance.DbTags)if(existing.TagName==name){tag=existing;return true;}
   var root=TagSourceManager.TagRoot;
   if(!root.IsSet)return false;
   var parent=typeof(Tag).GetField("m_parentUID",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);
   if(parent==null || parent.FieldType!=typeof(UID))return false;
   object created=new Tag("Outwardz.AetherialEndeavors.Crossbow",name);
   // The fixed-UID constructor leaves the parent empty. Attach it to the
   // existing root before registration so RefreshTags cannot replace the root.
   parent.SetValue(created,root.UID);tag=(Tag)created;
   TagSourceManager.Instance.DbTags.Add(tag);TagSourceManager.Instance.RefreshTags(true);
   SideLoader.SL.Log("Aetherial Endeavors: registered the missing Crossbow item tag.");return true;
  }
  public static string[] TextureFiles(SideLoader.SLPack pack,string folder,string extension)
  {
   var files=pack.GetFiles(folder,extension);
   if(pack.Name!="ProboinaBackpackExpansion")return files;
   var kept=new List<string>();
   foreach(var file in files)
   {
    bool skip=false;
    if(Path.GetFileName(file)=="_MainTex_unused.png" && Path.GetFileName(folder).Equals("mat_itm_backpackMage",StringComparison.OrdinalIgnoreCase))
    {
     string full=Path.Combine(folder,Path.GetFileName(file));
     if(File.Exists(full))
     {
      using(var stream=File.OpenRead(full))using(var sha=SHA256.Create())
      {
       string hash=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
       skip=UnusedImageHash(hash);
      }
     }
    }
    if(!skip)kept.Add(file);
   }
   return kept.ToArray();
  }
  public static bool UnusedImageHash(string hash){return hash=="30d7a50dd7282de820a0879b49e8c51a3e2b6aa7c4fd7eb8b4acbb174b6556d6";} // Filled from downloaded originals before building.
 }
}
namespace UnityEngine {public class Object {public static implicit operator bool(Object x){return x!=null;}}}
public struct UID {public string m_value;}
public struct Tag {public static Tag None;public string TagName;public UID UID{get{return new UID();}}public bool IsSet{get{return true;}} public Tag(string id,string name){TagName=name;}}
public class TagSourceManager:UnityEngine.Object {public static TagSourceManager Instance;public static Tag TagRoot{get{return Tag.None;}}public List<Tag> DbTags{get{return null;}}public void RefreshTags(bool value){}}
namespace SideLoader
{
 public class SL_StatusEffect {} public class SL_Item {}
 public class SLPack {public string Name{get{return null;}}public string[] GetFiles(string path,string extension){return null;}}
 public static class SL {public static void Log(string value){}}
}
