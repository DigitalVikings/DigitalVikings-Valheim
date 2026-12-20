<#
.SYNOPSIS
    Inspects Valheim Unity AssetBundles, Prefab hierarchies/components, and Localization tables offline using AssetsTools.NET.

.DESCRIPTION
    Autonomous asset extraction helper for Valheim modding.
    Reads SoftRef manifests, serialized MonoBehaviours, GameObject hierarchies, ItemDrop prefabs,
    and embedded English localization strings directly from Valheim's data files without launching the game.

.PARAMETER Search
    Search SoftRef manifests for prefabs or assets matching this substring (e.g., "axe", "boar", "chest").

.PARAMETER Prefab
    Inspect a specific prefab's complete GameObject child transform hierarchy, attached components, and serialized MonoBehaviour fields (e.g., "Boar", "piece_chest_wood", "AxeIron").

.PARAMETER Localization
    Search Valheim's embedded English localization dictionary by $key or English text (e.g., "item_backstab", "tame", "comfort").

.PARAMETER ValheimPath
    Optional custom path to the Valheim installation folder. Defaults to Steam standard.

.PARAMETER Rebuild
    Force rebuilding the asset-inspector tool before executing.

.EXAMPLE
    .\inspect-assets.ps1 -Search axe
    .\inspect-assets.ps1 -Prefab Boar
    .\inspect-assets.ps1 -Prefab piece_chest_wood
    .\inspect-assets.ps1 -Localization item_backstab
#>
[CmdletBinding()]
param (
    [Alias("s")]
    [string]$Search,

    [Alias("p")]
    [string]$Prefab,

    [Alias("l")]
    [string]$Localization,

    [Alias("ab")]
    [string]$AuditBundle,

    [switch]$Balance,

    [string]$Category = "all",

    [switch]$Json,

    [Alias("v")]
    [string]$ValheimPath,

    [switch]$Rebuild
)

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectDir = Join-Path $scriptDir "asset-inspector"
$projectFile = Join-Path $projectDir "asset-inspector.csproj"
$dllPath = Join-Path $projectDir "bin\Debug\net8.0\asset-inspector.dll"

# Locate dotnet executable with SDK support
$dotnet = "dotnet"
$localDotnet = Join-Path $env:LocalAppData "Microsoft\dotnet\dotnet.exe"
if (Test-Path $localDotnet) {
    $dotnet = $localDotnet
}

# Build if DLL does not exist or rebuild requested
if ($Rebuild -or !(Test-Path $dllPath)) {
    Write-Host "[Asset-Inspector] Building asset inspector tool..." -ForegroundColor Cyan
    & $dotnet build $projectFile -v q --nologo
    if ($LASTEXITCODE -ne 0) {
        Write-Error "[Asset-Inspector] Build failed. Ensure .NET SDK is installed."
        exit $LASTEXITCODE
    }
}

$cliArgs = @()
if ($Search) { $cliArgs += "--search", $Search }
if ($Prefab) { $cliArgs += "--prefab", $Prefab }
if ($Localization) { $cliArgs += "--localization", $Localization }
if ($AuditBundle) { $cliArgs += "--audit-bundle", $AuditBundle }
if ($Balance) { $cliArgs += "--balance", "--category", $Category }
if ($Json) { $cliArgs += "--json" }
if ($ValheimPath) { $cliArgs += "--valheim-path", $ValheimPath }

if ($cliArgs.Count -eq 0) {
    & $dotnet $dllPath --help
    exit 0
}

& $dotnet $dllPath @cliArgs
exit $LASTEXITCODE
