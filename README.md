# Aetherial Endeavors Fixes 0.1.61

A compatibility mod for **Aetherial Endeavors** in **Outward Definitive Edition**. It fixes interactions between mods that affect area loading, co-op, quests, NPCs, skills and equipment.

**[Download 0.1.61](https://github.com/Valk117/Aetherial-Endeavors-Fixes/releases/tag/v0.1.61)** · [Browse 154 C# files](https://github.com/Valk117/Aetherial-Endeavors-Fixes/tree/v0.1.61/source/src) · [Build instructions](source/README.md) · [Tests and checksums](TESTING.md) · [Changelog](CHANGELOG.md)

## What changes during play

The patcher reads supported mods and prepares corrected copies **in memory**. It leaves the installed DLLs, XML files and folders of other mods unchanged. The runtime plugin applies gameplay fixes while Outward runs.

**To uninstall**, close Outward, remove both Fixes components and restart. This stops the patches. [Saved progress, corrected NPC records and settings](TESTING.md#what-can-remain-after-removal) can remain.

## Files in the release

The [installable ZIP](https://github.com/Valk117/Aetherial-Endeavors-Fixes/releases/download/v0.1.61/Outwardz-Aetherial_Endeavors_Fixes-0.1.61.zip) contains exactly two DLLs, both version `0.1.61.0`. It contains no installer, embedded assemblies or third-party DLLs.

| Component | What it does |
| --- | --- |
| [AetherialEndeavorsFixes.Patcher.dll](source/src/Preloader.cs) | Checks supported files and supplies corrected copies to BepInEx and SideLoader in memory. |
| [AetherialEndeavorsFixes.Runtime.dll](source/src/RuntimePlugin.cs) | Applies gameplay and compatibility patches while Outward runs. |

The [build script](source/Build-From-Source.ps1#L23-L40) compiles the helper code into the patcher. Names such as [Bank016](source/src/BankCollision.cs#L3-L7) and [Loader016](source/src/SideLoaderItems.cs#L5-L9) identify C# classes inside that DLL. Their numbers refer to earlier fixes. The [helper code](source/src/InMemoryHelpers.cs#L15-L52) copies the required methods into the in-memory version of the supported mod.

## Reviewing the code

| Question | Where to look |
| --- | --- |
| Which files qualify for changes? | The [repair engine](source/src/RepairEngine.cs#L91-L161) checks file fingerprints against [93 rules](source/src/KnownRepairs.cs) and skips unrecognized files. The [index](source/SupportedLocations.json) lists the target packages and paths. Gameplay patches run separately. |
| How are DLLs loaded? | The patcher writes corrected DLL bytes to a [memory stream](source/src/AssemblyRepairs.cs#L54-L61). The [session loader](source/src/SessionLoader.cs#L39-L123) checks the original again before loading those bytes. Unregistered paths use the normal file loader. |
| How does SideLoader get corrected XML? | [Content reads](source/src/SideLoaderContent.cs#L142-L168) and [active loader checks](source/src/RuntimeFiles.cs#L39-L74) keep the changes tied to the supported SideLoader instance. |
| How are missing folders handled? | [Kazite Blademaster](source/src/KazitePackRepair.cs#L21-L90) can read verified files from the local mod manager cache. [Loki’s Backpack Enchantments](source/src/LokisBackpackPackRepair.cs#L19-L62) uses verified installed files. Both supply [virtual folders](source/src/SideLoaderContent.cs#L26-L72) in memory. |
| How are helper methods compiled? | [Member signatures](source/src/HelperSignatures.cs) let the patcher compile its helper methods without loading game types at startup. |

Both full-pack tests left **14,021 checked files unchanged** outside Fixes in the plugin and patcher folders. A separate [uninstall test](TESTING.md#isolated-removal-and-compatibility-tests) found **zero active Fixes patches** after restarting.

## Versions and dependencies

The [package manifest](package/manifest.json) requires BepInExPack Outward 5.4.19 and SideLoader 3.8.4. The [runtime plugin](source/src/RuntimePlugin.cs#L8-L17) uses a soft dependency for load order. Individual features such as [startup optimization](source/src/StartupOptimizer.cs#L25-L35) can skip SideLoader if it is missing. Install both dependencies for the full pack. The [player guide](package/README.md) covers gameplay changes and pack defaults.

**Older installations.** The [original 0.1.59 upload](https://github.com/Valk117/Aetherial-Endeavors-Fixes/tree/41249f19db9526b792f250958ce8e0de01117454) and the earlier manual 0.1.61 installer mentioned in the [changelog](CHANGELOG.md) predate this release ZIP. Older builds could change installed files. If you need to undo those older edits, reinstall the affected mods from their original packages. Uninstalling this ZIP from a clean profile requires no reinstallation of other mods.

## Credits

See the [package credits](CREDITS.md) and [project list](source/SupportedLocations.json). Additional acknowledgements go to the creators of these mods.

- blueishdomdev for SharedRecipes, Dsze for Mendicants and RobOne for ImmersiveTime
- Schnabeldoktor for Alchemist and DLC Arrows, and Steadfasty for Warlock Skill Tree
- saifa for Kazite Blademaster, Outward_Modding for Loki’s Backpack Enchantments and vik for Backpack Additions
- Tchernobill for Fast Load, ModifAmorphic for RespecPotions and Transmorphic, feykat for Elemental Armory and Zenethian for Hold to Aim Bows

The [MIT license](LICENSE) applies to this project’s own code. The game and third-party mods retain their own licenses and are installed separately.
