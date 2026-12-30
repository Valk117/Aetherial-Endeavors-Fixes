# Building Aetherial Endeavors Fixes 0.1.61

Build on Windows with the .NET Framework 4 compiler, BepInExPack_Outward 5.4.19, Outward Definitive Edition and SideLoader 3.8.4. Game and upstream mod assemblies are local build references. They are not distributed with Fixes.

Run the following from this directory in PowerShell. Change the two example paths to match your own profile and game installation.

~~~powershell
$bep = 'C:\Path\To\Profile\BepInEx'
$managed = 'C:\Path\To\Outward_Defed\Outward Definitive Edition_Data\Managed'
.\Build-From-Source.ps1 -BepInExCoreDirectory "$bep\core" -GameManagedDirectory $managed
~~~

If SideLoader is outside the profile's BepInEx/plugins/sinai-dev-SideLoader folder, supply its full DLL path with -SideLoaderAssemblyPath. Use an empty output folder for a release build. The default is build under this directory.

## Package contents

Copy only the two build outputs to their corresponding package folders.

| Build output | Package folder |
| --- | --- |
| AetherialEndeavorsFixes.Patcher.dll | patchers |
| AetherialEndeavorsFixes.Runtime.dll | plugins |

The mod manager places these under the selected profile's BepInEx tree. Avoid installing a manual second copy or loading an older patcher alongside this one.

## Reviewing the startup code

The patcher reads supported inputs at startup and checks fingerprints. SessionLoader uses BepInEx's plugin loading paths to load verified compatibility changes in memory. SideLoaderContent serves corrected content to the supported SideLoader in that session. The runtime uses the same verified identities for its compatibility checks. Preserve fingerprint checks when supporting a new version.

The patcher contains ordinary compiled methods for the SideLoader, Enchantments Viewer and Bank of Aurai fixes. InMemoryHelpers reads those methods from the current patcher and maps their member references to the target's types. HelperSignatures declares the member signatures needed to compile the helpers without loading game types during startup. No extra DLLs are embedded. Only the transformed copies in memory receive these methods.

Removing the package stops its hooks on the next launch. This cannot undo changes made by older file-based releases. Restore affected mods from verified originals before testing a clean install.
