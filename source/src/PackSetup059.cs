using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using Obj = UnityEngine.Object;

namespace AetherialEndeavorsFixes
{
    // Only patch call sites in known builds. No patches to Unity, global logging or scenes.
    internal static class PackSetup059
    {
        static ManualLogSource log;
        internal static void Install(ManualLogSource logger)
        {
            log = logger;
            var h = new Harmony("Outwardz.AetherialEndeavorsFixes.PackSetup059");
            try
            {
                if(DonorSceneFixes.SupportedGame(BepInEx.Paths.ManagedPath))
                {
                    UnityEngine.SceneManagement.SceneManager.sceneLoaded+=InspectPrisma;
                    h.Patch(AccessTools.DeclaredMethod(typeof(SNPC),"Init",Type.EmptyTypes),
                        transpiler:new HarmonyMethod(typeof(PackSetup059),"FlowerLod"));
                }
            }
            catch(Exception e){log.LogWarning("Flower LOD guard inactive: "+e.Message);}
            Hook(h,"SideLoader","SideLoader.CustomItems","5da977a019f2158e9217a0e86c4be05a039ea0cd1a1ba6a78a759aa2931d9052",
                "CreateCustomItem","Persistence",false,4);
            Hook(h,"Dragon Knight","LastStand.LastStandManager","42905b38b0334c63d87b76eb3aa67b3734e44170386afa0b6060e723e845031e",
                "MakeFreshObject","Persistence",false,4);
            Hook(h,"VikBackpackExpansion","VikBackPackExpansion.VikBackPackExpansion+<>c","98850aa801ff9e172c531198eb8429212e081dbe090cd8a92121f106b399beee",
                "<SL_OnPacksLoaded>b__5_0","Persistence",false,0);
            Hook(h,"OutwardUE5Overhaul","OutwardUE5Overhaul.Pipeline.NaniteAndPBRMaterialEngine","bdb5e85bd11002cc4721031f1e24cf2ed1b576553cbab6a17ef9cd66dfe16c30",
                "UpgradeMaterialPBR","MaterialChecks",false,4);
            Hook(h,"Outward_Champions_of_Elatt","Champions_of_Elatt.ItemVisualCleanup","2a50e742d0eee9aeec686ac768b3ca1ea2828376477d7e9dd83e84739a03d895",
                "StripPhysics","HasPhysicsTarget",true,1);
        }

        // SNPC.Init tries to add a second distance controller to the flower's
        // billboard. Respect an enabled parent only when it already lists this renderer.
        static IEnumerable<CodeInstruction> FlowerLod(IEnumerable<CodeInstruction> source)
        {
            var code=source.ToList();
            var calls=code.Where(c=>{
                MethodInfo m=c.operand as MethodInfo;
                return c.opcode==OpCodes.Callvirt && m!=null && m.IsGenericMethod && m.DeclaringType==typeof(Component) &&
                    m.Name=="GetComponent" && m.ReturnType==typeof(LODGroup) && m.GetParameters().Length==0;
            }).ToArray();
            if(calls.Length!=1) return code;
            calls[0].opcode=OpCodes.Call;
            calls[0].operand=AccessTools.Method(typeof(PackSetup059),"ExistingFlowerGroup");
            return code;
        }
        static LODGroup ExistingFlowerGroup(Component component)
        {
            var own=component.GetComponent<LODGroup>();
            if(own || component.name!="GiantBlueFlower_Billboard")return own;
            var renderer=component as Renderer;
            if(!renderer)return own;
            for(var p=component.transform.parent;p;p=p.parent)
            {
                if(p.name!="GiantBlueFlower")continue;
                var group=p.GetComponent<LODGroup>();
                if(group && group.enabled && group.gameObject.activeInHierarchy)
                    foreach(var lod in group.GetLODs())
                        if(lod.renderers!=null && Array.IndexOf(lod.renderers,renderer)>=0)return group;
            }
            return own;
        }

        const string PrismaPath = "Interactions/NPCs/NPC_Minor/UNPC_DLC_Prisma_Trainer/HumanSNPC/Mech_arma/Center/pelvis/spine/Torso/Clavicle_R/topArm_right/Arm2_right/hand_right/WeaponModel";
        static void InspectPrisma(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if(scene.name!="Harmattan")return;
            var model=GameObject.Find("/"+PrismaPath);
            if(!model || model.scene!=scene || model.transform.Find("AEF_PrismaBox"))return;
            var original=model.GetComponent<BoxCollider>();
            if(!original || !original.enabled || original.isTrigger || original.attachedRigidbody ||
                model.GetComponents<Collider>().Length!=1 || !model.GetComponent<MeshRenderer>() ||
                model.transform.localScale!=new Vector3(-1f,1f,1f))return;
            // Cancel the model's reflection on a collision-only child. Reflect the
            // local center as well so the hand, mesh and box stay in the same place.
            var holder=new GameObject("AEF_PrismaBox");
            holder.SetActive(false);
            try
            {
                holder.layer=model.layer;
                holder.tag=model.tag;
                var t=holder.transform;
                t.SetParent(model.transform,false);
                t.localScale=model.transform.localScale;
                Vector3 scale=t.lossyScale;
                if(scale.x<=0 || scale.y<=0 || scale.z<=0){ Obj.Destroy(holder);return; }
                var box=holder.AddComponent<BoxCollider>();
                box.size=original.size;
                box.center=Vector3.Scale(original.center,t.localScale);
                box.sharedMaterial=original.sharedMaterial;
                box.contactOffset=original.contactOffset;
                original.enabled=false;
                holder.SetActive(true);
                log.LogInfo("Harmattan Prisma weapon collision uses positive scale.");
            }
            catch(Exception e)
            {
                original.enabled=true;
                holder.SetActive(false);
                Obj.Destroy(holder);
                log.LogWarning("Prisma collider retained: "+e.Message);
            }
        }

        static void Hook(Harmony h, string assembly, string name, string hash, string method, string handler, bool prefix, int count)
        {
            try
            {
                var t=RoutineModDiagnostics.FindType(assembly,name,hash);
                if(t==null)return;
                var target=AccessTools.GetDeclaredMethods(t).Single(m=>m.Name==method && m.GetParameters().Length==count);
                var hook=new HarmonyMethod(typeof(PackSetup059),handler);
                if(prefix)h.Patch(target,prefix:hook);
                else h.Patch(target,transpiler:hook);
                log.LogInfo("Pack setup check active for "+name+"."+method);
            }
            catch(Exception ex){log.LogWarning("Skipped "+name+"."+method+": "+ex.Message);}
        }

        static IEnumerable<CodeInstruction> Persistence(IEnumerable<CodeInstruction> source)
        {
            var keep=AccessTools.Method(typeof(Obj),"DontDestroyOnLoad",new[]{typeof(Obj)});
            var guarded=AccessTools.Method(typeof(PackSetup059),"KeepRoot");
            foreach(var ins in source)
            {
                if(ins.opcode==OpCodes.Call && Equals(ins.operand,keep))ins.operand=guarded;
                yield return ins;
            }
        }
        static void KeepRoot(Obj target)
        {
            // Child lifetime follows the parent. SideLoader attaches items to CloneHolder,
            // Last Stand already walks to the root, and Vik mounts visuals on a parent.
            // Do not reparent the child or make its scene persistent.
            var go=target as GameObject;
            var component=target as Component;
            if(go && go.transform.parent || component && component.transform.parent)return;
            Obj.DontDestroyOnLoad(target);
        }

        static IEnumerable<CodeInstruction> MaterialChecks(IEnumerable<CodeInstruction> source)
        {
            var code=source.ToList();
            var has=AccessTools.Method(typeof(Material),"HasProperty",new[]{typeof(string)});
            var test=AccessTools.Method(typeof(PackSetup059),"CanReadSmoothness");
            // Check both the cached property flag and the conditional initial value.
            var matches=new List<CodeInstruction>();
            for(int i=1;i<code.Count;i++)
                if(code[i-1].opcode==OpCodes.Ldstr && Equals(code[i-1].operand,"_Smoothness") &&
                   code[i].opcode==OpCodes.Callvirt && Equals(code[i].operand,has)) matches.Add(code[i]);
            if(matches.Count==2)
                foreach(var c in matches){c.opcode=OpCodes.Call;c.operand=test;}
            else log.LogWarning("Unexpected smoothness check layout. Left graphics overhaul unchanged.");
            return code;
        }
        static bool CanReadSmoothness(Material material,string property)
        {
            if(!material || !material.HasProperty(property))return false;
            var shader=material.shader;
            if(!shader)return false;
            int index=shader.FindPropertyIndex(property);
            if(index<0)return false;
            var type=shader.GetPropertyType(index);
            return type==ShaderPropertyType.Float || type==ShaderPropertyType.Range;
        }

        static bool HasPhysicsTarget(int __0)
        {
            // The pack requests cleanup of an optional visual. Never substitute another
            // weapon or disable its physics. Run the original if the item is present.
            if(__0!=-1950)return true;
            var manager=ResourcesPrefabManager.Instance;
            if(manager==null || manager.GetItemPrefab(__0)!=null)return true;
            log.LogInfo("Champions optional visual -1950 is absent. No physics cleanup required.");
            return false;
        }
    }
}
