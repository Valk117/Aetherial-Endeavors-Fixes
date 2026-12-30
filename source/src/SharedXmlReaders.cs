using System;
using System.Collections.Generic;
using System.Xml.Serialization;
using System.Linq;
namespace AetherialEndeavorsFixes {
 public static class SharedXmlReaders {
  public static Dictionary<Type,XmlSerializer> Build(Type[] types) {
   if(types==null||types.Length==0)throw new ArgumentException("No registered SideLoader types.");
   // AssemblyLoad can register the identical Type more than once. Individual
   // serializers already ignore duplicate includes; the batch must do so too.
   types=types.Distinct().ToArray();
   var importer=new XmlReflectionImporter();
   foreach(var type in types)importer.IncludeType(type);
   var maps=new XmlMapping[types.Length];
   for(int i=0;i<types.Length;i++)maps[i]=importer.ImportTypeMapping(types[i]);
   var serializers=XmlSerializer.FromMappings(maps);
   if(serializers==null||serializers.Length!=types.Length)throw new InvalidOperationException("Incomplete shared serializer batch.");
   var result=new Dictionary<Type,XmlSerializer>();
   for(int i=0;i<types.Length;i++) {
    if(serializers[i]==null)throw new InvalidOperationException("Missing shared serializer.");
    result.Add(types[i],serializers[i]);
   }
   return result;
  }
 }
}
