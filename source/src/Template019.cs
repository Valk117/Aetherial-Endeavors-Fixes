using System;using System.IO;using System.Collections.Generic;using System.Security.Cryptography;
namespace AetherialInjected {
 public static class Loader019 {
  public static string[] TextureFiles(SideLoader.SLPack pack,string folder,string extension) {
   var files=Loader016.TextureFiles(pack,folder,extension);
   if(pack.Name!="Champions of Elatt")return files;
   var kept=new List<string>();
   foreach(var file in files) {
    string name=Path.GetFileName(file);bool skip=false;
    if(name=="new cloth.png"||name=="asdasd_MainTex.png"||name=="ss_MainTex.png"||name=="_sGenTex.png"||name=="s_EmissionTex.png") {
     try {skip=Unused(name,Path.GetFileName(folder).ToLowerInvariant(),Hash(Path.Combine(folder,name)),Hash(Path.Combine(folder,"properties.xml")));}
     catch(IOException){}catch(UnauthorizedAccessException){}
    }
    if(!skip)kept.Add(file);
   }
   return kept.ToArray();
  }
  static string Hash(string path){if(!File.Exists(path))return null;using(var stream=File.OpenRead(path))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
  public static bool Unused(string name,string folder,string hash,string properties){return name=="s_EmissionTex.png" && folder=="mat_env_spellbladeclaymore" && hash=="383c0d61609c5c504dcf6da729d84732cc3c90ed5887b2b53661358160ceb174" && properties=="3b6710fca5023dd2aab95dda65f3c914c67e8c473b2d6c8d3cfb4759621038ac" ||
   name=="new cloth.png" && folder=="mat_cha_whitepriestarmor" && hash=="69dd49d6d13038c21cc21b371883e826ddf92667b6c22957904656709f31fbcf" && properties=="ee68aeed669ff9a16b6e28cd67b84dd396ee8e2e201819b6277f147d5b97b914" ||
   name=="ss_MainTex.png" && folder=="mat_cha_kintsugiarmorvariante" && hash=="52f8d00319ee38cc6e2bbe817358352d7fb8561412d478619ebf4829ed73408b" && properties=="0e08bc1fb1d4c19c28449c955de9b7424777437a01c98702a6b3b90c1a6611c4" ||
   name=="_sGenTex.png" && folder=="mat_cha_kintsugiarmorvariante" && hash=="de9a464c4cbc6bc7f519a8a6ae1e70fd5029e5e6bbc6a9a4f01eb51745d5081e" && properties=="0e08bc1fb1d4c19c28449c955de9b7424777437a01c98702a6b3b90c1a6611c4" ||
   name=="asdasd_MainTex.png" && folder=="mat_cha_calixaarmora" && hash=="5ba6b494f60cef536b544b6b4d3b4a85f9fc1386a8410fd30e15c27dcb4aa3e4" && properties=="2a61cdcbe4997625636581d87311f3cfc18631c3069650d7d5adca1b4cdd21a0";}
 }
 public static class Loader016 {public static string[] TextureFiles(SideLoader.SLPack pack,string folder,string extension){return null;}}
}
namespace SideLoader {public class SLPack {public string Name{get{return null;}}}}
