using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
 internal sealed class SpellbindVisualAsset : MonoBehaviour { }
 internal static class SpellbindVisualOwnershipFix
 {
  const string Owner="Outwardz.AetherialEndeavorsFixes.SpellbindVisualOwnership";
  const string Key="TormentBlast_NormalScorch_VfxScorch";
  static GameObject holder,asset;
  static string Hash(string file){using(var stream=File.OpenRead(file))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
  internal static void Install(string managed,ManualLogSource logger)
  {
   var h=new Harmony(Owner);h.UnpatchSelf();
   try{
    var side=AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a=>a.GetName().Name=="SideLoader");if(side==null)return;
    if(Hash(side.Location)!="5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052"||Hash(Path.Combine(managed,"Assembly-CSharp.dll"))!="01acb2e4bf1026868f021233bbd923f50a4d971e24582412879cca955f7adfa7")throw new InvalidOperationException("Unsupported SideLoader or game assembly.");
    var type=side.GetType("SideLoader.SL_PlayVFX",true);var key=type.GetNestedType("VFXPrefabs",BindingFlags.Public|BindingFlags.NonPublic);
    if(key==null||!Enum.IsDefined(key,Key))throw new InvalidOperationException("Expected Torment visual enum unavailable.");
    var getter=AccessTools.Method(type,"GetVfxSystem",new[]{key});if(getter==null||getter.ReturnType!=typeof(GameObject))throw new InvalidOperationException("Unsupported visual lookup signature.");
    h.Patch(getter,postfix:new HarmonyMethod(typeof(SpellbindVisualOwnershipFix),"AfterLookup"));
    h.Patch(AccessTools.Method(typeof(PlayVFX),"StartInit",Type.EmptyTypes),prefix:new HarmonyMethod(typeof(SpellbindVisualOwnershipFix),"BeforeInit"));
    logger.LogInfo("Spellbind visual ownership fix ready: each effect owns its playback instance.");
   }catch(Exception ex){h.UnpatchSelf();logger.LogWarning("Spellbind visual ownership fix inactive; original visual lookup retained. "+ex);}
  }
  static void AfterLookup(object __0,ref GameObject __result)
  {
   if(__0==null||__0.ToString()!=Key||!__result||!__result.GetComponent<VFXSystem>())return;
   // SideLoader's native resource is valid. Preserve it and mark a private
   // resource copy so only this known asset gets independent playback.
   if(!asset){
    if(!holder){holder=new GameObject("Aetherial Endeavors visual assets");holder.SetActive(false);UnityEngine.Object.DontDestroyOnLoad(holder);}
    asset=UnityEngine.Object.Instantiate(__result,holder.transform,false);asset.name=__result.name;asset.SetActive(false);asset.AddComponent<SpellbindVisualAsset>();
   }
   __result=asset;
  }
  static void BeforeInit(PlayVFX __instance)
  {
   // Runtime status clones share the template's VFX reference. Reparenting it
   // into the first status destroys that reference when the status expires.
   if(__instance&&__instance.VFX&&__instance.VFX.GetComponent<SpellbindVisualAsset>())__instance.VfxAlreadyInst=false;
  }
 }
}
