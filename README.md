# Aetherial Endeavors Fixes 0.1.61

A compatibility mod for **Aetherial Endeavors** in **Outward Definitive Edition**. It fixes interactions between mods that affect area loading, co-op, quests, NPCs, skills and equipment.

**[Download 0.1.61](https://github.com/Valk117/Aetherial-Endeavors-Fixes/releases/tag/v0.1.61)** · [Browse 154 C# files](https://github.com/Valk117/Aetherial-Endeavors-Fixes/tree/v0.1.61/source/src) · [Build instructions](source/README.md) · [Tests and checksums](TESTING.md) · [Changelog](CHANGELOG.md)

## What runs when Outward starts

Fixes checks the installed mods and applies compatible changes **in memory for that session**. Fixes leaves other mods’ DLLs, XML files and folders unchanged. Close Outward, remove both Fixes components and restart to stop the patches.

The [installable ZIP](https://github.com/Valk117/Aetherial-Endeavors-Fixes/releases/download/v0.1.61/Outwardz-Aetherial_Endeavors_Fixes-0.1.61.zip) contains two DLLs, both version `0.1.61.0`.

| Component | What it does |
| --- | --- |
| [AetherialEndeavorsFixes.Patcher.dll](source/src/Preloader.cs) | Prepares verified copies of supported mods and supplies them to BepInEx and SideLoader during loading. |
| [AetherialEndeavorsFixes.Runtime.dll](source/src/RuntimePlugin.cs) | Applies gameplay and compatibility patches while Outward runs. |

The [build script](source/Build-From-Source.ps1) compiles helper methods directly into the patcher. The ZIP contains no embedded assemblies, separate helper DLLs or installer.

## Reviewing the code

| Question | Where to look |
| --- | --- |
| Which files qualify for changes? | The [repair engine](source/src/RepairEngine.cs#L91-L161) checks file fingerprints against the [rules](source/src/KnownRepairs.cs). The [file index](source/SupportedLocations.json) lists these 93 rules. Gameplay patches run separately. |
| How are DLLs loaded? | The [session loader](source/src/SessionLoader.cs#L39-L123) hooks two BepInEx loading paths and rechecks each registered file before loading the copy from memory. |
| How does SideLoader get corrected XML? | [Content reads](source/src/SideLoaderContent.cs#L142-L168) and [active loader checks](source/src/RuntimeFiles.cs#L39-L74) keep the changes tied to the supported SideLoader instance. |
| How are missing folders handled? | [Kazite Blademaster](source/src/KazitePackRepair.cs#L21-L90) can use a verified local cache. [Loki’s Backpack Enchantments](source/src/LokisBackpackPackRepair.cs#L19-L62) uses verified installed files. Both supply [virtual folders](source/src/SideLoaderContent.cs#L26-L72) in memory. |
| Where did the old helper assemblies go? | [Helper methods](source/src/InMemoryHelpers.cs) and [member signatures](source/src/HelperSignatures.cs) are part of the patcher. |
| What can remain after removal? | Review [settings, save data and logs](TESTING.md#what-can-remain-after-removal). |

**Removal check** · The full-pack tests found **0 changes across 14,021 files** outside Fixes in the plugin and patcher folders. A separate uninstall test found **0 active Fixes patches** after restarting. [See the method and results](TESTING.md).

## Versions and dependencies

The [manifest](package/manifest.json) lists BepInExPack Outward 5.4.19 and SideLoader 3.8.4. The [player guide](package/README.md) covers gameplay changes and pack defaults.

Earlier builds could change installed files. Removing this release cannot undo those edits. Reinstall affected mods from their original packages for a clean comparison. The [original 0.1.59 upload](https://github.com/Valk117/Aetherial-Endeavors-Fixes/tree/41249f19db9526b792f250958ce8e0de01117454) remains in the history. It predates the later manual 0.1.59 fixes.

## Credits

See the [package credits](CREDITS.md) and [project list](source/SupportedLocations.json). Additional acknowledgements go to the creators of these mods.

- blueishdomdev for SharedRecipes, Dsze for Mendicants and RobOne for ImmersiveTime
- Schnabeldoktor for Alchemist and DLC Arrows, and Steadfasty for Warlock Skill Tree
- saifa for Kazite Blademaster, Outward_Modding for Loki’s Backpack Enchantments and vik for Backpack Additions
- Tchernobill for Fast Load, ModifAmorphic for RespecPotions and Transmorphic, feykat for Elemental Armory and Zenethian for Hold to Aim Bows

The [MIT license](LICENSE) applies to this project’s own code. The game and third-party mods retain their own licenses and are installed separately.
