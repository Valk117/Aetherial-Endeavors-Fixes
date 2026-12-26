using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Xml.Serialization;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using System.Reflection.Emit;
namespace AetherialEndeavorsFixes {
 public sealed class StartupOptimizer:UnityEngine.MonoBehaviour {
  BepInEx.Logging.ManualLogSource Logger;
  ConfigEntry<bool> enabledSetting;
  Type serializerType;
  EventInfo beforeLoad;
  Action callback;
  bool attempted;
  static StartupOptimizer active;
  Harmony harmony;
  Func<Type[]> currentTypes;
  Type[] warmedTypes;
  Dictionary<Type,XmlSerializer> warmedCache;
  Dictionary<Type,XmlSerializer> ownedReaders;
  public void Initialize(BepInEx.Logging.ManualLogSource logger, ConfigFile config) {
   Logger=logger;
   enabledSetting=config.Bind("Startup","Enabled",true,"Reduce SideLoader startup overhead with shared XML readers and efficient initial debug-console text. Disable and restart to use original startup behavior.");
   if(!enabledSetting.Value)return;
   try {
    var assembly=AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a=>a.GetName().Name=="SideLoader");
    if(assembly==null)return; // SideLoader is optional for the fixes package.
    string hash;
    using(var stream=File.OpenRead(assembly.Location))using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
    if(hash!="5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052"&&hash!="d56a937169c353096818b9a73c8c2aecce65eb2c4eb291dd79d4b717494c14ec") {
     Logger.LogWarning("Startup optimization inactive: unrecognized SideLoader build. Original loading is retained.");return;
    }
    serializerType=assembly.GetType("SideLoader.Serializer",true);
    currentTypes=(Func<Type[]>)Delegate.CreateDelegate(typeof(Func<Type[]>),serializerType.GetProperty("SLTypes",BindingFlags.Public|BindingFlags.Static).GetGetMethod());
    beforeLoad=assembly.GetType("SideLoader.SL",true).GetEvent("BeforePacksLoaded",BindingFlags.Public|BindingFlags.Static);
    if(beforeLoad==null||beforeLoad.EventHandlerType!=typeof(Action))throw new InvalidOperationException("Unexpected SideLoader startup event.");
    active=this;
    harmony=new Harmony("Outwardz.AetherialEndeavorsFixes.Startup");
    harmony.Patch(serializerType.GetMethod("GetXmlSerializer",BindingFlags.Public|BindingFlags.Static),new HarmonyMethod(typeof(StartupOptimizer),"CheckRegisteredTypes"));
    var console=assembly.GetType("SideLoader.UI.Modules.DebugConsole",true);
    var ctor=console.GetConstructor(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,new[]{typeof(UnityEngine.GameObject)},null);
    if(ctor==null||ctor.GetMethodBody().ExceptionHandlingClauses.Count!=0)throw new InvalidOperationException("Unexpected SideLoader console constructor.");
    harmony.Patch(ctor,null,null,new HarmonyMethod(typeof(StartupOptimizer),"ConsoleConstructor"));
    callback=Warmup;
    Logger.LogInfo("Shared XML reader optimization ready; waits for all plugin types before pack loading.");
   }catch(Exception ex){if(harmony!=null)harmony.UnpatchSelf();Logger.LogWarning("Startup optimization inactive; original loading retained. "+ex.GetType().Name+": "+ex.Message);}
  }
  static IEnumerable<CodeInstruction> ConsoleConstructor(IEnumerable<CodeInstruction> input) {
   var code=input.ToList();
   int ui=code.FindIndex(i=>i.operand is MethodInfo&&((MethodInfo)i.operand).Name=="ConstructUI");
   int start=ui+2;
   int setter=code.FindIndex(i=>i.operand is MethodInfo&&((MethodInfo)i.operand).Name=="set_text"&&((MethodInfo)i.operand).DeclaringType==typeof(UnityEngine.UI.InputField));
   var field=code.Select(i=>i.operand as FieldInfo).FirstOrDefault(f=>f!=null&&f.Name=="s_preInitMessages"&&f.FieldType==typeof(List<string>));
   if(ui<0||start<0||setter<4||field==null||code[start].opcode!=OpCodes.Ldstr||(string)code[start].operand!=""||code[start+1].opcode!=OpCodes.Stloc_0||code[setter-3].opcode!=OpCodes.Ldarg_0||code[setter-2].opcode!=OpCodes.Ldfld||code[setter-1].opcode!=OpCodes.Ldloc_0)throw new InvalidOperationException("Console startup loop differs from the verified build.");
   var load=new CodeInstruction(OpCodes.Ldsfld,field);load.labels.AddRange(code[start].labels);
   code.RemoveRange(start,setter-3-start);
   code.InsertRange(start,new[]{load,new CodeInstruction(OpCodes.Call,typeof(ConsoleStartupText).GetMethod("Build")),new CodeInstruction(OpCodes.Stloc_0)});
   return code;
  }
  public static void ReportConsoleBuild(int history,int shown) {
   if(active!=null)active.Logger.LogInfo("Console startup view built from "+history+" messages; displays "+shown+" characters while retaining full message history and disk logs.");
  }
  void Start(){if(beforeLoad!=null&&callback!=null)beforeLoad.AddEventHandler(null,callback);}
  static void CheckRegisteredTypes() {
   // Prefix always permits the original cache lookup to run. No reader is
   // forced on a caller. Array.Resize replaces SLTypes when a type is added.
   if(active==null||active.warmedTypes==null)return;
   try {
    if(!ReferenceEquals(active.currentTypes(),active.warmedTypes))active.ReleasePreparedReaders();
   }catch(Exception ex){active.ReleasePreparedReaders();active.Logger.LogWarning("Reader cache validation reverted to original loading: "+ex.Message);}
  }
  void ReleasePreparedReaders() {
   warmedTypes=null;
   if(warmedCache!=null&&ownedReaders!=null)foreach(var pair in ownedReaders) {
    XmlSerializer existing;
    if(warmedCache.TryGetValue(pair.Key,out existing)&&ReferenceEquals(existing,pair.Value))warmedCache.Remove(pair.Key);
   }
   ownedReaders=null;warmedCache=null;
   Logger.LogInfo("Additional XML types registered; released prepared readers so original loading includes the new types.");
  }
  void Warmup() {
   if(attempted||!enabledSetting.Value)return;
   attempted=true;
   var watch=Stopwatch.StartNew();
   Dictionary<Type,XmlSerializer> cache=null;
   var added=new List<Type>();
   try {
    var typesProperty=serializerType.GetProperty("SLTypes",BindingFlags.Public|BindingFlags.Static);
    var cacheField=serializerType.GetField("xmlCache",BindingFlags.NonPublic|BindingFlags.Static);
    if(typesProperty==null||cacheField==null||cacheField.FieldType!=typeof(Dictionary<Type,XmlSerializer>))throw new InvalidOperationException("Unexpected SideLoader XML cache layout.");
    var registered=(Type[])typesProperty.GetValue(null,null);
    var types=registered.ToArray();
    cache=(Dictionary<Type,XmlSerializer>)cacheField.GetValue(null);
    if(cache==null)throw new InvalidOperationException("XML cache was not initialized.");
    var prepared=SharedXmlReaders.Build(types);
    var current=(Type[])typesProperty.GetValue(null,null);
    if(!types.SequenceEqual(current))throw new InvalidOperationException("Registered XML types changed during reader preparation.");
    // Main-thread startup event: preserve every existing cached instance. If
    // publication fails, remove only the new entries and retain the old cache.
    foreach(var pair in prepared)if(!cache.ContainsKey(pair.Key)){cache.Add(pair.Key,pair.Value);added.Add(pair.Key);}
    ownedReaders=added.ToDictionary(t=>t,t=>prepared[t]);warmedCache=cache;warmedTypes=registered;
    Logger.LogInfo("Prepared "+added.Count+" shared XML readers in "+watch.Elapsed.TotalSeconds.ToString("F3")+"s; retained existing readers and all "+types.Length+" registered content types.");
   }catch(Exception ex) {
    if(cache!=null)foreach(var type in added)cache.Remove(type);
    ownedReaders=null;warmedCache=null;warmedTypes=null;
    Logger.LogWarning("Shared XML preparation skipped; original loading retained. "+ex.GetType().Name+": "+ex.Message);
   }
  }
  void OnDestroy(){if(beforeLoad!=null&&callback!=null)beforeLoad.RemoveEventHandler(null,callback);if(harmony!=null)harmony.UnpatchSelf();if(active==this)active=null;}
 }
}
