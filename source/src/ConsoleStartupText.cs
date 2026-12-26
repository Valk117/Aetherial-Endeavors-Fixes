using System;
using System.Collections.Generic;
using System.Text;
namespace AetherialEndeavorsFixes {
 public static class ConsoleStartupText {
  // Matches DebugConsole.Log's existing visible-text limit. Neither message
  // list is changed; complete startup history remains available to diagnostics.
  public static string Build(List<string> messages) {
   const int limit=10000;
   var text=new StringBuilder(limit);
   for(int i=messages.Count-1;i>=0&&text.Length<limit;i--) {
    if(text.Length>0)text.Append("\r\n",0,Math.Min(2,limit-text.Length));
    var message=messages[i];
    if(!string.IsNullOrEmpty(message))text.Append(message,0,Math.Min(message.Length,limit-text.Length));
   }
   StartupOptimizer.ReportConsoleBuild(messages.Count,text.Length);
   return text.ToString();
  }
 }
}
