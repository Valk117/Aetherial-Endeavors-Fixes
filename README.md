# Aetherial Endeavors Fixes 0.1.61

Compatibility fixes for the Aetherial Endeavors modpack in **Outward Definitive Edition**. This cumulative build covers area changes, co-op, NPCs, quests, equipment, skills and other interactions between mods.

**[Download the tested 0.1.61 ZIP](https://github.com/Valk117/Aetherial-Endeavors-Fixes/releases/download/v0.1.61/Outwardz-Aetherial_Endeavors_Fixes-0.1.61.zip)** · [Browse all 154 C# files](source/src) · [Build from source](source/README.md) · [Test results and removal checks](TESTING.md)

## What changed in 0.1.61

Fixes applies compatibility changes **in memory for the current game session**. Other mods keep their installed DLL and XML files. Removing the patcher and runtime and restarting Outward stops these changes. Ordinary game progress, settings and logs can remain.

The package contains two assemblies, `AetherialEndeavorsFixes.Patcher.dll` and `AetherialEndeavorsFixes.Runtime.dll`, both version `0.1.61.0`. The [build script](source/Build-From-Source.ps1) compiles helper methods into the patcher. There are no embedded helper DLLs or separate installers.

## Code guide

| What to check | Where to look |
| --- | --- |
| How the patcher checks supported versions and prepares changes | [Preloader](source/src/Preloader.cs), [repair engine](source/src/RepairEngine.cs), [repair rules](source/src/KnownRepairs.cs) and [supported locations](source/SupportedLocations.json) |
| How BepInEx loads the corrected copies for this session | [Session loader](source/src/SessionLoader.cs) and [runtime file checks](source/src/RuntimeFiles.cs) |
| How SideLoader reads corrected content | [SideLoader content](source/src/SideLoaderContent.cs), [pack handling](source/src/SideLoaderPacks.cs) and [trainer checks](source/src/TrainerPrerequisiteFix.cs) |
| How helper methods are applied | [In-memory helpers](source/src/InMemoryHelpers.cs) and [member signatures](source/src/HelperSignatures.cs) |
| Where the gameplay patches start | [Runtime plugin](source/src/RuntimePlugin.cs) |

The [package README](package/README.md) describes the fixes, co-op behavior and balance changes. See the [manifest](package/manifest.json) for dependencies and the [changelog](CHANGELOG.md) for individual changes.

**Upgrading from an older build**  
Earlier versions could edit other mods on disk. Removing 0.1.61 cannot undo those older edits. Reinstall affected mods from their original packages for a clean baseline. The [0.1.59 source snapshot](https://github.com/Valk117/Aetherial-Endeavors-Fixes/tree/41249f19db9526b792f250958ce8e0de01117454) remains available for comparison.

[Credits](CREDITS.md) · [MIT license](LICENSE) for the project's own code. Game and third-party mod assemblies are local build references and are excluded from the release.
