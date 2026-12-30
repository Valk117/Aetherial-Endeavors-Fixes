# Checking Aetherial Endeavors Fixes 0.1.61

[Release and downloads](https://github.com/Valk117/Aetherial-Endeavors-Fixes/releases/tag/v0.1.61) · [Tagged source](https://github.com/Valk117/Aetherial-Endeavors-Fixes/tree/v0.1.61/source/src) · [Build instructions](source/README.md) · [SHA-256 checksums](#sha-256-checksums)

**Both full-pack runs finished with zero errors.** All 14,021 checked files outside Fixes in the plugin and patcher folders kept their original hashes. In a separate removal test on a smaller profile, the next launch loaded zero Fixes assemblies and registered zero Fixes patches.

## Reproduce the removal check

Use an isolated Outward Definitive Edition Mono profile with BepInExPack Outward 5.4.19, SideLoader 3.8.4 and the mods you want to check. Start with clean copies. Earlier builds could leave files changed on disk.

1. Launch once without Fixes, then close Outward. Record the file names and SHA-256 hashes under `BepInEx/plugins`, `BepInEx/patchers` and `BepInEx/core`. Keep the comparison outside those folders.
2. Install [**Outwardz-Aetherial_Endeavors_Fixes-0.1.61.zip**](https://github.com/Valk117/Aetherial-Endeavors-Fixes/releases/download/v0.1.61/Outwardz-Aetherial_Endeavors_Fixes-0.1.61.zip). GitHub’s two “Source code” archives are for building. The installable ZIP contains the two DLLs below and six package files.
3. Launch the game. In `BepInEx/LogOutput.log`, look for `Session-only loader ready` and `Running fixes runtime 0.1.61.0`. With the supported SideLoader copy, also check for `Session loaded SideLoader from SideLoader.dll`. Keep a copy of the log before restarting.
4. Close Outward. Uninstall Fixes through the mod manager. For a manual install, remove only the Fixes package folders or its files from both locations below. Leave BepInEx, SideLoader and the other mods in place.
5. Relaunch, close Outward and compare the same files with step 1. SideLoader should load normally. The Fixes startup messages should be absent and the original files should match. Reinstalling Fixes should restore its startup messages.

| Under the active profile’s `BepInEx` folder | File to check |
| --- | --- |
| `patchers` | `AetherialEndeavorsFixes.Patcher.dll` |
| `plugins` | `AetherialEndeavorsFixes.Runtime.dll` |

A manager may put each DLL inside a subfolder called `Outwardz-Aetherial_Endeavors_Fixes`. Check both locations for old manual copies if the messages still appear after removal.

## What can remain after removal

- **Settings and logs.** BepInEx can keep logs and the Fixes configuration. For a fresh pack profile, [Fast Load defaults](source/src/RuntimeFiles.cs#L78-L159) use a fingerprint stored in Fixes’ own configuration. Editing Fast Load settings disables the override.
- **Game preferences and progress.** The game can save the [Show HUD preference](source/src/FreshCharacterHud.cs#L31-L49) for a new character. Learned recipes can remain in saves. For specific [Harmattan trainers](source/src/HarmattanLeoPlacementFix.cs#L70-L111), the mod corrects position, health and death flags in SideLoader records. Outward can keep these corrections when it saves.
- **Earlier file changes.** This version cannot restore files already changed by older builds. Reinstall affected mods from clean packages if needed.

Diagnostics stay local. When SharedRecipes is active, [recipe IDs pass between players](source/src/SharedRecipeCoop.cs#L199-L213) through the game’s co-op session.

## Full modpack tests

| Offline run | Errors | Existing warnings | Checks |
| --- | ---: | ---: | --- |
| Copied solo save | 0 | 99 | Area travel, quest restoration, merchants and trainers |
| Two new split-screen characters | 0 | 100 | Both players reached Cierzo with their HUDs visible |

The Unity and BepInEx logs matched the existing warning lists. Both runs recorded 273 distinct patch registrations. Each of the four trainer corrections ran once. A reload with 20 quests queued no old popups. Separate checks confirmed that new quest updates and completions still appeared.

These runs did not test online multiplayer, every third-party version or every route through the game.

## Isolated removal and compatibility tests

The smaller profile included SideLoader, Custom Attributes, Immersive Time and Proboina’s Backpack Expansion. A local observer counted active patch targets at the offline menu. The observer is a test tool and is excluded from the release.

| Launch | Fixes DLLs loaded | Fixes targets | Unity exceptions |
| --- | ---: | ---: | ---: |
| Clean supported install | 2 | 131 | 0 |
| Reinstalled after removal | 2 | 131 | 0 |
| Recognized SideLoader copy previously repaired by an older build | 2 | 131 | 0 |

**Removal and reinstall.** The test removed only the two Fixes folders with the game closed. It did not use a mod manager’s uninstall button. The original SideLoader DLL was already in place and its hash matched before launch. No Fixes assemblies or patches loaded. The same five Unity exceptions appeared before installation and after removal. Each message and the two lines that followed matched the baseline. Reinstalling Fixes brought the count back to zero.

**Unsupported file check.** For one separate launch, the test script changed the fingerprint of a disposable SideLoader copy without changing its executable code. Fixes skipped the Thief XML change and its equipment bonus. The two original Thief exceptions returned. The Immersive Time and Custom Attributes fixes stayed active, with 124 targets in total. The test script restored its disposable copy at the end of this check, before the removal test.

The test script also restored the disposable profile’s original SideLoader after the older-version test. After each check, all 360 pre-existing files under plugins, patchers and core matched their original hashes. Six configuration files also matched across launches after the first run. A pre-existing Custom Attributes version warning appeared in all five runs.

## SHA-256 checksums

Compare the downloaded files with the values below. Both DLLs report version `0.1.61.0`. The assembly checks covered 617 patcher methods and 1,336 runtime methods. They found no embedded assemblies or references to the older numbered template assemblies.

**Outwardz-Aetherial_Endeavors_Fixes-0.1.61.zip**

```text
3E7D731C62A66ACE39B564CBDA3AD4A72BF7266E3769D7BCE60065BBE4619173
```

**AetherialEndeavorsFixes.Patcher.dll**

```text
8D7ADB0A9BFDA1B6BD0D08CBC63E5B670E0F3A2809C8F597A4F5CB9C55959A96
```

**AetherialEndeavorsFixes.Runtime.dll**

```text
1BD578232CBAA1E08EB4017E3C7AD039FBC77AB4769892435CF8C87E662E30CA
```

GitHub’s [tagged source ZIP](https://github.com/Valk117/Aetherial-Endeavors-Fixes/archive/refs/tags/v0.1.61.zip) contained all 167 files from the release commit. The build script compiled all 154 C# files. Both rebuilt DLLs matched the packaged binaries after excluding the compiler timestamp and the per-build module identifier. The checksums above are for the original release files.
