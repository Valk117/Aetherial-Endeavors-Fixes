# Aetherial Endeavors Fixes · 0.1.59

Source for the [Outwardz package on Thunderstore](https://thunderstore.io/c/outward/p/Outwardz/Aetherial_Endeavors_Fixes/). This mod fixes compatibility issues in the Aetherial Endeavors pack for Outward Definitive Edition.

**Why the versions differ.** The 0.1.59 upload changed only the version in [manifest.json](package/manifest.json). Both DLLs, all 146 C# files and the build script were unchanged from 0.1.58. That is why the plugin identifies itself as 0.1.58 and the [changelog](CHANGELOG.md) starts there. This snapshot preserves the original version strings.

## What runs at startup

The [BepInEx preloader](source/src/Preloader.cs) automatically applies persistent repairs to supported files in the active profile. It has no base game assembly targets.

| Component | What it changes |
| --- | --- |
| [Repair engine](source/src/RepairEngine.cs) and [repair rules](source/src/KnownRepairs.cs) | Match known input fingerprints, transform supported mod DLLs or XML, check the output fingerprint, back up originals and record replacements. Unknown versions are skipped. |
| [Kazite Blademaster](source/src/KazitePackRepair.cs) and [Loki’s Backpack Enchantments](source/src/LokisBackpackPackRepair.cs) | Reconstruct missing SideLoader folders from verified local content where possible and repair specific XML definitions. |
| [Fast Load preset](source/src/FastLoadPreset.cs) | When the pack and Fast Load are detected, the patcher can overwrite eight Fast Load preferences, including existing choices. It saves changes before checking the settings schema. |
| [Runtime plugin](source/src/RuntimePlugin.cs) | Installs Harmony patches and gameplay fixes in memory. Some changes, such as the HUD setting for new characters, can persist through ordinary game settings. |

The main rule list covers 22 DLL names and 71 XML names. The [original inventory](package/supported-files.json) omits 13 XML names. Use **KnownRepairs.cs** for the main list and inspect the separate folder repairs above. The startup work for Custom Attributes, Crusaders Equipment and Immersive Time is in [StartupRepairs058.cs](source/src/StartupRepairs058.cs).

### Backups and removal

Back up your profile before testing. File repairs persist after disabling the mod. The patcher stores its repair journal and originals under `BepInEx/cache/ValCoopCompatibility`. Clearing that cache can remove the backups.

The [original recovery script](package/Restore-Originals.ps1) handles journaled replacements with matching fingerprints. It does not reverse all folder repairs or restore Fast Load preferences. Close Outward and disable the patch before restoring. Use a profile backup for a full rollback, or reinstall affected mods and restore your settings separately.

## Build and verify

Use Windows PowerShell with the .NET Framework 4 compiler, BepInExPack Outward 5.4.19, SideLoader 3.8.4 and your installed Outward Definitive Edition managed assemblies. The [original build notes](source/README.md) describe the references. The original manifest lists only BepInEx. SideLoader is also a compile-time reference.

From the repository root, substitute the two paths below and run the [build script](source/Build-From-Source.ps1).

```powershell
$profile = 'D:\Profiles\MyOutwardProfile'
$game = 'D:\SteamLibrary\steamapps\common\Outward\Outward_Defed'
.\source\Build-From-Source.ps1 -BepInExCoreDirectory "$profile\BepInEx\core" -GameManagedDirectory "$game\Outward Definitive Edition_Data\Managed" -OutputDirectory "$PWD\build"
```

The two outputs are `ValCoopCompatibility.Patcher.dll` and `AetherialEndeavorsFixes.Runtime.dll`. The seven helper libraries are build intermediates embedded in the patcher. Game assemblies and third-party mods are excluded from this repository.

### Published 0.1.59 SHA-256 checksums

| Original file | SHA-256 |
| --- | --- |
| Thunderstore ZIP | `d5225257721adbb16f1944d40cd7896b8e7562d17407123678efa477efc5c2e8` |
| Runtime DLL | `44ae76f567d89865c5e171f0c9308ef23a5041d4b3ef26025c818aa7cde68d16` |
| Patcher DLL | `60873f31e770819cb44b4b1ca66a1beb9024abbed0c87545fb6153af68532391` |

The hashes identify the original downloads. New builds can have different assembly identifiers and timestamps. A local rebuild matched the published assemblies when comparing method names, instruction listings and initialized field data with module identifiers normalized. This check does not compare every metadata field or embedded resource.

For a direct comparison, the files under `source/` correspond to `plugins/AetherialEndeavorsFixes/source/` in the original ZIP. [Test results](TESTING.md) cover local play, area transitions, saved data and specific regression checks. Three-player online co-op was outside the scope of those tests.

## Credits and license

See [original mod credits](CREDITS.md) and the [MIT license](LICENSE). The license applies to this project’s own code. The original game and third-party mods retain their respective licenses.
