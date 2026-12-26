[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)] [string] $BepInExCoreDirectory,
    [Parameter(Mandatory = $true)] [string] $GameManagedDirectory,
    [string] $OutputDirectory,
    [string] $SideLoaderAssemblyPath
)
$ErrorActionPreference = 'Stop'
$patchSourceRoot = [IO.Path]::GetDirectoryName($MyInvocation.MyCommand.Path)
if ([string]::IsNullOrEmpty($OutputDirectory)) { $OutputDirectory = Join-Path $patchSourceRoot 'build' }
$patchCompiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $patchCompiler)) {
    $patchCompiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
$patchCore = [IO.Path]::GetFullPath($BepInExCoreDirectory)
$patchOutput = [IO.Path]::GetFullPath($OutputDirectory)
$patchBep = Join-Path $patchCore 'BepInEx.dll'
$patchCecil = Join-Path $patchCore 'Mono.Cecil.dll'
foreach ($patchRequired in @($patchCompiler, $patchBep, $patchCecil)) {
    if (-not (Test-Path -LiteralPath $patchRequired -PathType Leaf)) { throw "Required build input missing: $patchRequired" }
}
[IO.Directory]::CreateDirectory($patchOutput) | Out-Null
$patchTemplate = Join-Path $patchOutput 'InjectionTemplate.dll'
& $patchCompiler '/nologo' '/optimize+' '/target:library' ('/out:' + $patchTemplate) (Join-Path $patchSourceRoot 'src\InjectionTemplate.cs')
if ($LASTEXITCODE -ne 0) { throw "Template compilation failed: $LASTEXITCODE" }
$patchTemplate015 = Join-Path $patchOutput 'Template015.dll'
& $patchCompiler '/nologo' '/optimize+' '/target:library' ('/out:' + $patchTemplate015) (Join-Path $patchSourceRoot 'src\Template015.cs')
if ($LASTEXITCODE -ne 0) { throw "Template015 compilation failed: $LASTEXITCODE" }
$patchTemplate016 = Join-Path $patchOutput 'Template016.dll'
& $patchCompiler '/nologo' '/optimize+' '/target:library' ('/out:' + $patchTemplate016) (Join-Path $patchSourceRoot 'src\Template016.cs')
if ($LASTEXITCODE -ne 0) { throw "Template016 compilation failed: $LASTEXITCODE" }
$patchTemplate017 = Join-Path $patchOutput 'Template017.dll'
& $patchCompiler '/nologo' '/optimize+' '/target:library' ('/out:' + $patchTemplate017) (Join-Path $patchSourceRoot 'src\Template017.cs')
if ($LASTEXITCODE -ne 0) { throw "Template017 compilation failed: $LASTEXITCODE" }
$patchTemplate019 = Join-Path $patchOutput 'Template019.dll'
& $patchCompiler '/nologo' '/optimize+' '/target:library' ('/out:' + $patchTemplate019) (Join-Path $patchSourceRoot 'src\Template019.cs')
if ($LASTEXITCODE -ne 0) { throw "Template019 compilation failed: $LASTEXITCODE" }
$patchTemplate021 = Join-Path $patchOutput 'Template021.dll'
& $patchCompiler '/nologo' '/optimize+' '/target:library' ('/out:' + $patchTemplate021) (Join-Path $patchSourceRoot 'src\Template021.cs')
if ($LASTEXITCODE -ne 0) { throw "Template021 compilation failed: $LASTEXITCODE" }
$patchBankTemplate = Join-Path $patchOutput 'BankTemplate016.dll'
$patchBankReferences = @('UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.PhysicsModule.dll') | ForEach-Object { '/r:' + (Join-Path $GameManagedDirectory $_) }
& $patchCompiler '/nologo' '/optimize+' '/target:library' ('/out:' + $patchBankTemplate) @patchBankReferences (Join-Path $patchSourceRoot 'src\BankTemplate016.cs')
if ($LASTEXITCODE -ne 0) { throw "Bank template compilation failed: $LASTEXITCODE" }
$patchSources = @('AssemblyInfo.cs','AssemblyRepairs.cs','ExtraRepairs.cs','Repairs014.cs','Repairs015.cs','TemplateInjector015.cs','Repairs016.cs','TemplateInjector016.cs','Repairs017.cs','Repairs019.cs','Repairs020.cs','Repairs021.cs','Repairs022.cs','KnownRepairs.cs','Preloader.cs','RepairEngine.cs') | ForEach-Object { Join-Path $patchSourceRoot ('src\' + $_) }
$patchDestination = Join-Path $patchOutput 'ValCoopCompatibility.Patcher.dll'
$patchSources += Join-Path $patchSourceRoot 'src\KazitePackRepair.cs'
$patchSources += Join-Path $patchSourceRoot 'src\LokisBackpackPackRepair.cs'
$patchSources += Join-Path $patchSourceRoot 'src\WarlockDevourSoulBalance.cs'
$patchSources += Join-Path $patchSourceRoot 'src\SharedRecipeSyncRepair.cs'
$patchSources += Join-Path $patchSourceRoot 'src\FastLoadPreset.cs'
$patchSources += Join-Path $patchSourceRoot 'src\StartupRepairs058.cs'
$patchArguments = @('/nologo','/optimize+','/target:library',('/out:' + $patchDestination),('/r:' + $patchBep),('/r:' + $patchCecil),('/resource:' + $patchTemplate + ',InjectionTemplate.dll'),('/resource:' + $patchTemplate015 + ',Template015.dll'),('/resource:' + $patchTemplate016 + ',Template016.dll'),('/resource:' + $patchBankTemplate + ',BankTemplate016.dll'),('/resource:' + $patchTemplate017 + ',Template017.dll'),('/resource:' + $patchTemplate019 + ',Template019.dll'),('/resource:' + $patchTemplate021 + ',Template021.dll')) + $patchSources
& $patchCompiler @patchArguments
if ($LASTEXITCODE -ne 0) { throw "Compilation failed: $LASTEXITCODE" }
Write-Output "Built $patchDestination"
$patchManaged = [IO.Path]::GetFullPath($GameManagedDirectory)
$patchRuntimeReferences = @((Join-Path $patchCore 'BepInEx.dll'), (Join-Path $patchCore '0Harmony.dll'), (Join-Path $patchManaged 'Assembly-CSharp.dll'), (Join-Path $patchManaged 'Assembly-CSharp-firstpass.dll'), (Join-Path $patchManaged 'Photon3Unity3D.dll'), (Join-Path $patchManaged 'UnityEngine.dll'), (Join-Path $patchManaged 'UnityEngine.CoreModule.dll'), (Join-Path $patchManaged 'UnityEngine.AnimationModule.dll'), (Join-Path $patchManaged 'UnityEngine.AIModule.dll'), (Join-Path $patchManaged 'UnityEngine.UI.dll'), (Join-Path $patchManaged 'UnityEngine.UIModule.dll'))
foreach ($patchReference in $patchRuntimeReferences) {
    if (-not (Test-Path -LiteralPath $patchReference -PathType Leaf)) { throw "Missing runtime build reference: $patchReference" }
}
$patchRuntimeSources = @('ReportedInfusionFixes.cs','RuntimeAssemblyInfo.cs','RuntimePlugin.cs','StatusActivationVisualFix.cs','ImpactResistanceCap.cs','SpellbindVisualOwnershipFix.cs','JinxVisualFix.cs','SpellslingerHitFix.cs','GoldenVowBoonFix.cs','AnimationEventCopyFix.cs','AnimationEventKnown.cs','BladefallBoonFix.cs','BladefallDamageSourceFix.cs','TrainerPrerequisiteFix.cs','SceneExitFix.cs','StartupOptimizer.cs','SharedXmlReaders.cs','ConsoleStartupText.cs','QuickSlotLoadFix.cs','JoinSynchronizationFix.cs','RuntimeKnown.cs','RunicBarrierCompatibility.cs','RunicBarrierEffects.cs','RunicBarrierKnown.cs','AudioTransitionDiagnostics.cs','NpcContinuationDispatcher.cs','SynchronizedNpcThreadFix.cs','ThiefEquipment.cs', 'NavigationDiagnostics.cs','DonorSceneFixes.cs','LanternLifetimeFix.cs','BasicInteractionLifetimeFix.cs','GatheringNotificationFix.cs','TrainerIdentityFix.cs','MendicantsCompatibility.cs','MendicantsJinxMerge.cs','MendicantsKnown.cs','ChampionsKnown.cs') | ForEach-Object { Join-Path $patchSourceRoot ('src\' + $_) }
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\QuickDrawStatusDataFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ReportedRecipeCompatibility.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\RunicChakramVisibilityFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\JadeLichNavigationRetryFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\TransmorphicVisualPoolFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\NpcWeaponDropNameFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ChampionsTextureSlotFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ReportedRuntimeLifetimeFixes.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\SceneRetentionFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\FoliageThreadRegistryRepair.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\FoliagePoolLookupRepair.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\SplitScreenCompatibility.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\LocalCoopOwnership.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\SerializedStatusLookupFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\LocalCoopOverlays.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\DevourSoulDamageLabelFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\CrusaderTrainerFactionFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\MinimapSceneLifetimeFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\SharedStashCompatibility.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\InfusionParticleBindingFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ReportedBergGuards.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\MassaAlbaCompatibility.cs'
$patchRuntimeReferences += Join-Path $patchManaged 'UnityEngine.ParticleSystemModule.dll'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ChampionsAudioLifetimeFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ChampionsAmbientMusicFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ChampionsSplitAudioPoolFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ReportedStartupDataFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\FoodSpeedRestFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\OrnatePistolForgeFireFix.cs'
$patchRuntimeReferences += Join-Path $patchManaged 'UnityEngine.AudioModule.dll'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\BunshinLifetimeFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\OnHitActorLifetimeFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\NinjutsuAttackFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\WarlockProtectionFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\WarlockDevourSoulMana.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\AvatarBoonReferenceFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\FeatherweightTagFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\WarlockSigilFallback.cs'
$patchRuntimeReferences += Join-Path $patchManaged 'UnityEngine.ImageConversionModule.dll'
$patchRuntimeReferences += Join-Path $patchManaged 'UnityEngine.PhysicsModule.dll'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\AvatarPrerequisiteCleanup.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\LeylineRuneCompatibility.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\AvatarEarthnationImpactFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\DefeatScenarioStateFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\EffectTypeRegistrationFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\AbrassarCommutatorIdentityFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ShellHorrorCoopStatsFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\AbrassarShellHorrorLifetimeFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ChampionsRolandQuestFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\SceneInteractionIdentityFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ClonedCharacterComponentFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\HeroicPeacemakerFootprintsFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\GrenadeImpactLaunchFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\HomingProjectileTargetFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\PressurePlateInitializationFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\AiHostilityTrackingFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\SaveSnapshotPathFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\OrstenStockFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ShopFocusLifetimeFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\FrozenVanguardAvatarIconFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\BergTrainerIdentityFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\DisintegrateCompatibility.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\OptionalClassfixesContent.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\BlackroseCookingMasterFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ElementalArmoryRecipeCompatibility.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\MonsoonLoreWalkerSpawnFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\SharedRecipeCoop.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\RemoteExplorerLanternPose.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\RoutineModDiagnostics.cs'
if ([string]::IsNullOrEmpty($SideLoaderAssemblyPath)) {
    $patchPlugins = Join-Path (Split-Path -Parent $patchCore) 'plugins'
    $SideLoaderAssemblyPath = Join-Path $patchPlugins 'sinai-dev-SideLoader\SideLoader.dll'
}
$patchSideLoader = [IO.Path]::GetFullPath($SideLoaderAssemblyPath)
if (!(Test-Path -LiteralPath $patchSideLoader)) { throw "Required build input missing: $patchSideLoader" }
$patchRuntimeReferences += $patchSideLoader
$patchRuntimeOutput = Join-Path $patchOutput 'AetherialEndeavorsFixes.Runtime.dll'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\EquipmentAttachmentFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\DjinnChakramPoseFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\EnergeticOverloadAnimationFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\PolearmGuardGripFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ReportedGameplayFixes.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ProjectileAndBackpackFixes.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\HarmattanLeoPlacementFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\PlateauArrivalDiagnostics.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\PlateauCompatibility.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\FreshCharacterHud.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\FollowupRepairs058.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\WindBulletFix.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\VegetationStudioLookupRepair.cs'
$patchRuntimeSources += Join-Path $patchSourceRoot 'src\ExtraRepairs058.cs'
$patchRuntimeArguments = @('/nologo','/optimize+','/target:library',('/out:' + $patchRuntimeOutput)) + @($patchRuntimeReferences | ForEach-Object { '/r:' + $_ }) + $patchRuntimeSources
& $patchCompiler @patchRuntimeArguments
if ($LASTEXITCODE -ne 0) { throw "Runtime compilation failed: $LASTEXITCODE" }
Write-Output "Built $patchRuntimeOutput"
Write-Output 'Use the BepInEx 5.4.19 Outward pack references. The supported mod fingerprints are intentionally fixed; do not remove those checks to force a newer release.'


