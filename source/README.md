# Build from source

Run Build-From-Source.ps1 with -BepInExCoreDirectory set to the core folder from BepInExPack_Outward 5.4.19 and -GameManagedDirectory set to Outward Definitive Edition_Data/Managed.

The build also uses SideLoader 3.8.4. Use -SideLoaderAssemblyPath if its DLL is outside the profile's BepInEx/plugins/sinai-dev-SideLoader folder.

Install build/ValCoopCompatibility.Patcher.dll under patchers and build/AetherialEndeavorsFixes.Runtime.dll under plugins. InjectionTemplate.dll is a build intermediate embedded in the patcher; do not install it separately.

Game and upstream mod assemblies are build references only and are not included. Repairs require exact input/output fingerprints. The runtime Thief repair activates only when its exact repaired XML is present. Keep those checks when extending the project.

SceneRetentionFix tracks the private AIPositioning instances made by the supported native game and detached static map-marker labels. It releases them with their owners, preserves templates and player marker pools, and performs no global sweep or forced garbage collection. It requires the native game fingerprint checked by DonorSceneFixes.SupportedGame.
