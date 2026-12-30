# Aetherial Endeavors Fixes 0.1.61 verification

[Download the tested package](https://github.com/Valk117/Aetherial-Endeavors-Fixes/releases/download/v0.1.61/Outwardz-Aetherial_Endeavors_Fixes-0.1.61.zip) · [Source](source/src) · [Build instructions](source/README.md)

| File | SHA-256 |
| --- | --- |
| Outwardz-Aetherial_Endeavors_Fixes-0.1.61.zip | 3E7D731C62A66ACE39B564CBDA3AD4A72BF7266E3769D7BCE60065BBE4619173 |
| AetherialEndeavorsFixes.Patcher.dll | 8D7ADB0A9BFDA1B6BD0D08CBC63E5B670E0F3A2809C8F597A4F5CB9C55959A96 |
| AetherialEndeavorsFixes.Runtime.dll | 1BD578232CBAA1E08EB4017E3C7AD039FBC77AB4769892435CF8C87E662E30CA |

These hashes identify the original package and its two DLLs. A local rebuild can have a different compiler timestamp and module identifier. The checks below cover offline play, split-screen and removal. They do not establish online multiplayer behavior or compatibility with every mod version.

## What changed for review

1. **Uninstallability.** Fixes no longer rewrites DLLs or XML in the installed mods. The patcher reads local inputs, checks supported file fingerprints and prepares corrected copies in memory. Two BepInEx loading hooks, `Chainloader.Start` and `Utility.TryResolveDllAssembly`, select those copies. SideLoader receives corrected reads for the session. This is runtime patching of supported local mods. It does not install replacement mods or an updater.
2. **Assembly names and contents.** Only `AetherialEndeavorsFixes.Patcher.dll` and `AetherialEndeavorsFixes.Runtime.dll` ship. Both identify as 0.1.61.0. No additional assemblies are embedded. The former helper logic is compiled into the named patcher. Some internal classes retain version suffixes to identify earlier repair implementations.
3. **Settings and data.** BepInEx may retain the Fixes configuration and logs. New characters enable the game’s Show HUD preference. Normal gameplay changes such as learned recipes and restored trainers can remain in saves. With Shared Recipes installed, recipe IDs pass through the game’s co-op session. Fixes does not transmit diagnostics to an external service. The README separates skill balance, town banking and the HUD default from bug fixes. The changelog describes the individual changes.

## Reproducing the removal check

Start with a fresh Outward Definitive Edition Mono profile with BepInExPack Outward 5.4.19 and SideLoader 3.8.4. Take hashes of other mods’ installed DLLs and content. Earlier Fixes releases can leave existing disk changes and should be excluded from this baseline.

Install the two components in the ZIP’s BepInEx routes. Start the game and check the log for `Session-only loader ready` and `Running fixes runtime 0.1.61.0`. Close Outward, uninstall the two components and relaunch. The two startup markers should disappear, SideLoader should still load and the previous hashes should match. Reinstalling should restore the markers.

## Results for this ZIP

Two full-pack runs used a copied solo save and two fresh split-screen characters. Both completed with no errors. The solo run matched all 99 previously recorded warnings and the split-screen run matched all 100. The latter reached Cierzo with both HUDs visible. Each of the four supported trainer corrections registered once. The 14,021 files checked under plugins and patchers outside Fixes, including the observer, were unchanged.

For five additional launches, I used a disposable profile with SideLoader and a smaller set of affected mods. I compared both Unity and BepInEx logs. The observer ran only in the test profiles.

| Launch | Fixes assemblies | Patch targets | Unity exception entries |
| --- | ---: | ---: | ---: |
| Installed with supported SideLoader | 2 | 131 | 0 |
| Simulated unrecognized SideLoader | 2 | 124 | 2 |
| Fixes removed and original SideLoader restored | 0 | 0 | 5 |
| Reinstalled with supported SideLoader | 2 | 131 | 0 |
| Supported SideLoader previously repaired by an older release | 2 | 131 | 0 |

All 360 pre-existing files in the smaller test profile’s plugins, patchers and core directories retained their original hashes after each test. The six configuration files had the same hashes from the first run through the last. I removed the package folders between launches to test uninstallation. I did not use a mod manager’s uninstall button.

For the unsupported case I changed the fingerprint of a disposable SideLoader copy without changing its executable code. The runtime kept the original Thief XML and disabled the associated equipment bonus. Two original enchantment errors matched the unpatched control. The unrelated Immersive Time and Custom Attributes fixes remained active. Restoring the supported loader and reinstalling Fixes cleared these errors. A pre-existing Custom Attributes version warning appeared on every small-profile launch.

The trainer checks ignored backup-only XML files. The full pack still applied all four trainer corrections. The changelog covers removal of older manual copies. The package contains no installer, source archive, test observer, game DLL or bundled third-party mod DLL. The [source and build instructions](source/README.md) are in this repository.
