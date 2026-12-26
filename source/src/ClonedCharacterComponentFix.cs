using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AetherialEndeavorsFixes
{
    internal static class ClonedCharacterComponentFix
    {
        static Type variables;
        static Type attributes;

        internal static void Install(ManualLogSource log)
        {
            variables = Protect("TrainersOfAurai", "aecfd8b2e133b35023a0960bf3226337e43d8562a73a05ac3769730c483670de",
                "Plugin+CharacterAwakePatch", "AuraiUtility.PlayerVariableComponent", "AddVariables", log);
            attributes = Protect("CustomAttributes", "a2e36ed474727985a8ac05037a5d2924879ea5c37112cbc2b8a569e33454cc48",
                "CustomAttributes.CustomAttributesBase+CharacterAwakePatch", "CustomAttributes.CustomAttributeComponent", "AddAttributes", log);
        }

        static Type Protect(string assemblyName, string expectedHash, string patchName, string componentName,
            string guard, ManualLogSource log)
        {
            var harmony = new Harmony("Outwardz.AetherialEndeavorsFixes.ClonedCharacterComponent." + assemblyName);
            try
            {
                var assembly = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(a =>
                    a.GetName().Name == assemblyName && File.Exists(a.Location));
                if (assembly == null) return null;
                string hash;
                using (var stream = File.OpenRead(assembly.Location)) using (var sha = SHA256.Create())
                    hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                if (hash != expectedHash) return null;
                var component = assembly.GetType(componentName, true);
                var postfix = AccessTools.DeclaredMethod(assembly.GetType(patchName, true), "Postfix", new[] { typeof(Character) });
                if (!typeof(Component).IsAssignableFrom(component) || postfix == null || !postfix.IsStatic || postfix.ReturnType != typeof(void))
                    throw new InvalidOperationException("Character component attachment changed.");
                harmony.Patch(postfix, prefix: new HarmonyMethod(typeof(ClonedCharacterComponentFix), guard));
                log.LogInfo("Character component cloning repair ready for " + assemblyName + ".");
                return component;
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                log.LogWarning("Character component cloning repair could not start for " + assemblyName + ". " + error);
                return null;
            }
        }

        // Both original postfixes only add a component, with no other initialization to skip.
        // A cloned Character already carries its serialized copy when its Awake runs.
        static bool AddVariables(Character __0) { return !__0 || variables == null || !__0.GetComponent(variables); }
        static bool AddAttributes(Character __0) { return !__0 || attributes == null || !__0.GetComponent(attributes); }
    }
}
