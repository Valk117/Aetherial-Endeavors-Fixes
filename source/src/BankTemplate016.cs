// Compiled against the actual Unity references, then injected only into the
// fingerprinted Bank of Aurai DLL. This template DLL is never installed.
using UnityEngine;
namespace AetherialInjected
{
 public static class Bank016
 {
  public static void AddCollision(GameObject source,GameObject clone)
  {
   if(!source || !clone || clone.transform.Find("AetherialBankCollision"))return;
   float height=1.8f,radius=0.3f;Vector3 center=new Vector3(0f,0.9f,0f);
   var controller=source.GetComponent<CharacterController>();
   var capsule=source.GetComponent<CapsuleCollider>();
   if(controller){height=controller.height;radius=controller.radius;center=controller.center;}
   else if(capsule && !capsule.isTrigger && capsule.direction==1){height=capsule.height;radius=capsule.radius;center=capsule.center;}
   // Invalid source geometry must not turn the bank into a giant obstacle.
   if(float.IsNaN(height)||float.IsInfinity(height)||float.IsNaN(radius)||float.IsInfinity(radius)||height<0.5f||height>3f||radius<0.1f||radius>0.8f||radius*2>height||float.IsNaN(center.x)||float.IsNaN(center.y)||float.IsNaN(center.z)||center.sqrMagnitude>9f)
   {height=1.8f;radius=0.3f;center=new Vector3(0f,0.9f,0f);}
   var body=new GameObject("AetherialBankCollision");
   body.layer=0; // Unity's Default layer collides with normal player movement.
   body.transform.SetParent(clone.transform,false);
   body.transform.localPosition=Vector3.zero;body.transform.localRotation=Quaternion.identity;body.transform.localScale=Vector3.one;
   var collision=body.AddComponent<CapsuleCollider>();
   collision.direction=1;collision.height=height;collision.radius=radius;collision.center=center;collision.isTrigger=false;collision.enabled=true;
  }
 }
}
