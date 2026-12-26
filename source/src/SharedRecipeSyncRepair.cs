using System.Linq;
using Mono.Cecil;

namespace ValCoopCompatibility
{
    internal static class SharedRecipeSyncRepair
    {
        internal static void Apply(ModuleDefinition module)
        {
            // The runtime replacement owns both hooks. The old callbacks modified
            // remote proxy characters on the current machine.
            var plugin = module.GetType("SharedRecipes.Plugin");
            foreach (string name in new[] { "NetworkLEvelLoader_UnPauseGameplay", "CharacterRecipeKnowledge_LearnRecipe" })
            {
                var hook = plugin.NestedTypes.Single(type => type.Name == name);
                var attribute = hook.CustomAttributes.Single(a => a.AttributeType.FullName == "HarmonyLib.HarmonyPatch");
                hook.CustomAttributes.Remove(attribute);
            }
        }
    }
}
