using System;using System.IO;using System.Security.Cryptography;using BepInEx.Logging;using HarmonyLib;using UnityEngine;
namespace AetherialEndeavorsFixes
{
 internal static class DonorSceneFixes
 {
  internal static bool Enabled;internal static ManualLogSource Log;static bool reportedAudio;
  internal static void Initialize(string plugins,string managed,ManualLogSource log)
  {
   Log=log;Enabled=false;
   try
   {
    if(!SupportedGame(managed)){log.LogWarning("Scene lifetime guards inactive: game assembly differs from the tested Outward Definitive Edition build.");return;}
    Enabled=FindSupported(plugins);
    log.LogInfo(Enabled?"Champions donor-scene lifetime guards ready (verified game and Champions build).":"Champions donor-scene guards inactive: no supported Champions 1.0.5 or 1.1.0 DLL was found.");
   }
   catch(Exception ex){log.LogWarning("Scene lifetime guard validation failed; other runtime fixes will still start. "+ex.GetType().Name+": "+ex.Message);}
  }
  // All runtime fixes target the same game assembly. Validate its contents once
  // at startup and revalidate if the installation or file metadata changes.
  static readonly object GameCheck = new object();
  static string gamePath;
  static long gameLength, gameWriteTime;
  static bool supported, warnedRead;
  internal static bool SupportedGame(string managed)
  {
   lock (GameCheck)
   {
    try
    {
     if (string.IsNullOrEmpty(managed)) return false;
     var file = new FileInfo(Path.Combine(managed, "Assembly-CSharp.dll"));
     if (!file.Exists) { gamePath = null; return false; }
     long length = file.Length, written = file.LastWriteTimeUtc.Ticks;
     if (gamePath == file.FullName && gameLength == length && gameWriteTime == written)
      return supported;
     gamePath = null;
     using (var stream = file.OpenRead())
     using (var sha = SHA256.Create())
     {
      var hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
      file.Refresh();
      if (!file.Exists || file.Length != length || file.LastWriteTimeUtc.Ticks != written) return false;
      supported = hash == ChampionsKnown.GameHash;
      gameLength = length;
      gameWriteTime = written;
      gamePath = file.FullName;
      return supported;
     }
    }
    catch (Exception error)
    {
     // An unavailable game file must not abort subsequent independent fixes.
     // Leave the cache empty so a later check can recover from a transient lock.
     gamePath = null;
     if (Log != null && !warnedRead)
     {
      warnedRead = true;
      Log.LogWarning("Could not verify Assembly-CSharp.dll. Skipping fixes that require this check. " + error.Message);
     }
     return false;
    }
   }
  }
  static bool MatchesChampion(string hash){return hash==ChampionsKnown.Hash105||hash==ChampionsKnown.Hash110||hash==ChampionsKnown.Hash110Fixed;}
  static bool FindSupported(string directory)
  {
   foreach(var file in Directory.GetFiles(directory,"Outward_Champions_of_Elatt.dll"))
   {
    if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)continue;
    {
     string hash=RuntimeFiles.Identity(file);
     if(MatchesChampion(hash))return true;
     if(Log!=null)Log.LogWarning("Champions DLL not recognized by scene lifetime guards; SHA256="+hash+". No version check was bypassed.");
    }
   }
   foreach(var child in Directory.GetDirectories(directory))
   {
    if(child.EndsWith(".disabled",StringComparison.OrdinalIgnoreCase)||child.EndsWith(".old",StringComparison.OrdinalIgnoreCase)||(File.GetAttributes(child)&FileAttributes.ReparsePoint)!=0)continue;
    if(FindSupported(child))return true;
   }
   return false;
  }
  internal static bool Shadow(SEScreenSpaceShadows effect,Light sun,bool initialized)
  {
   if(!Enabled||!effect||!initialized||sun)return true;
   // This is the same orphan cleanup Champions already does after unloading,
   // performed before rendering can dereference the destroyed donor-scene sun.
   effect.enabled=false;
   if(Log!=null)Log.LogInfo("Aetherial Endeavors: disabled an orphaned shadow effect before rendering. Its light had been destroyed.");
   return false;
  }
  internal static bool Audio(AmbienceSound ambience)
  {
   if(!Enabled||ambience)return true;
   // The async preload belongs to an ambience component whose scene is gone.
   // Shared cached sound instances belong to the manager and are left intact.
   if(!reportedAudio&&Log!=null){reportedAudio=true;Log.LogInfo("Aetherial Endeavors: discarded a late ambience callback for a destroyed scene object.");}
   return false;
  }
  [HarmonyPatch(typeof(SEScreenSpaceShadows),"OnPreRender")]
  static class ShadowPatch {static bool Prefix(SEScreenSpaceShadows __instance,Light ___sun,bool ___sunInitialized){return Shadow(__instance,___sun,___sunInitialized);}}
  [HarmonyPatch(typeof(AmbienceSound),"OnSoundLoaded")]
  static class AudioPatch {static bool Prefix(AmbienceSound __instance){return Audio(__instance);}}
 }
}
