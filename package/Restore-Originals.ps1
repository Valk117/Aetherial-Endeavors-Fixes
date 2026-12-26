[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory = $true)]
    [string] $ProfilePath
)

$ErrorActionPreference = 'Stop'
$repairProfile = [IO.Path]::GetFullPath($ProfilePath)
$repairBepRoot = Join-Path $repairProfile 'BepInEx'
$repairPlugins = [IO.Path]::GetFullPath((Join-Path $repairBepRoot 'plugins')).TrimEnd([IO.Path]::DirectorySeparatorChar)
$repairPrefix = $repairPlugins + [IO.Path]::DirectorySeparatorChar
$repairState = Join-Path $repairBepRoot 'cache\ValCoopCompatibility'
$repairJournal = Join-Path $repairState 'repairs.tsv'

function Get-RepairHash([string] $Path) {
    $repairSha = [Security.Cryptography.SHA256]::Create()
    $repairStream = [IO.File]::OpenRead($Path)
    try { return [BitConverter]::ToString($repairSha.ComputeHash($repairStream)).Replace('-', '').ToLowerInvariant() }
    finally { $repairStream.Dispose(); $repairSha.Dispose() }
}

function Assert-NoLinkedPath([string] $Path) {
    $repairCurrent = [IO.Path]::GetFullPath($Path)
    while ($repairCurrent) {
        if (Test-Path -LiteralPath $repairCurrent) {
            $repairItem = Get-Item -LiteralPath $repairCurrent -Force
            if (($repairItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "Linked paths are not supported: $repairCurrent"
            }
        }
        $repairParent = [IO.Directory]::GetParent($repairCurrent)
        if ($null -eq $repairParent) { break }
        $repairCurrent = $repairParent.FullName
    }
}

Assert-NoLinkedPath $repairPlugins
Assert-NoLinkedPath $repairJournal
if (-not (Test-Path -LiteralPath $repairJournal -PathType Leaf)) {
    throw "No repair journal found at $repairJournal. Select the r2modman profile where the patch was run."
}

$repairRestored = 0
$repairUnchanged = 0
$repairSkipped = 0
foreach ($repairLine in [IO.File]::ReadAllLines($repairJournal)) {
    if ([string]::IsNullOrWhiteSpace($repairLine)) { continue }
    $repairParts = $repairLine.Split([char]9)
    if ($repairParts.Length -ne 4 -or $repairParts[1] -notmatch '^[0-9a-f]{64}$' -or $repairParts[2] -notmatch '^[0-9a-f]{64}$') {
        throw 'Invalid repair journal record; no unverified path will be restored.'
    }
    $repairRelative = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($repairParts[3]))
    if ([IO.Path]::IsPathRooted($repairRelative)) { throw 'Absolute paths are not allowed in the repair journal.' }
    $repairTarget = [IO.Path]::GetFullPath((Join-Path $repairPlugins $repairRelative))
    if (-not $repairTarget.StartsWith($repairPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'A repair journal path leaves the selected profile; restoration stopped.'
    }
    Assert-NoLinkedPath $repairTarget
    $repairBackup = Join-Path $repairState ($repairParts[1] + '.original')
    Assert-NoLinkedPath $repairBackup
    if (-not (Test-Path -LiteralPath $repairTarget -PathType Leaf)) {
        Write-Warning "Skipped removed mod file: $repairRelative"
        $repairSkipped++
        continue
    }
    $repairCurrentHash = Get-RepairHash $repairTarget
    if ($repairCurrentHash -eq $repairParts[1]) {
        $repairUnchanged++
        continue
    }
    if ($repairCurrentHash -ne $repairParts[2]) {
        Write-Warning "Skipped file changed by an update or another edit: $repairRelative"
        $repairSkipped++
        continue
    }
    if (-not (Test-Path -LiteralPath $repairBackup -PathType Leaf) -or
        (Get-RepairHash $repairBackup) -ne $repairParts[1]) {
        throw "Original backup failed validation: $repairRelative"
    }
    if ($PSCmdlet.ShouldProcess($repairTarget, 'Restore the verified original mod file')) {
        $repairTemp = Join-Path ([IO.Path]::GetDirectoryName($repairTarget)) ('.vcp-' + [Guid]::NewGuid().ToString('N').Substring(0,8) + '.tmp')
        try {
            [IO.File]::WriteAllBytes($repairTemp, [IO.File]::ReadAllBytes($repairBackup))
            if ((Get-RepairHash $repairTarget) -ne $repairParts[2]) {
                throw "Target changed during restoration: $repairRelative"
            }
            [IO.File]::Replace($repairTemp, $repairTarget, [NullString]::Value)
            $repairRestored++
            Write-Output "RESTORED $repairRelative"
        }
        finally {
            if (Test-Path -LiteralPath $repairTemp) { Remove-Item -LiteralPath $repairTemp }
        }
    }
}
Write-Output "Restore complete: restored=$repairRestored alreadyOriginal=$repairUnchanged skipped=$repairSkipped"
Write-Output 'Keep Outward closed during restoration. Disable/uninstall the compatibility patch before the next launch, or it will repair the files again.'
if ($repairSkipped -gt 0) { exit 1 }
