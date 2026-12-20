<#
.SYNOPSIS
    Searches and audits all 14,000+ Valheim mods on Thunderstore offline.

.DESCRIPTION
    High-performance tool for discovering community mods, analyzing architectural patterns,
    inspecting Harmony hooks, and identifying gameplay white space. Uses local caching
    with 24-hour TTL and fast .NET 8 JSON indexing.

.PARAMETER Query
    Search keyword matched against mod name, owner, and description.

.PARAMETER Category
    Filter by category (e.g. 'Gameplay', 'Utility', 'Server-side', 'Client-side', 'Buildings').

.PARAMETER MinDownloads
    Minimum total downloads filter (e.g. 1000, 10000, 50000).

.PARAMETER Author
    Filter by package author / owner (e.g. 'Smoothbrain', 'Azumatt', 'ValheimModding').

.PARAMETER Sort
    Sort order: 'Downloads' (default), 'Rating', 'Updated', or 'Name'.

.PARAMETER Limit
    Maximum number of results to display (default: 25).

.PARAMETER Inspect
    Directly download, extract, and inspect a specific mod's Harmony hooks and architecture
    (e.g. -Inspect 'Smoothbrain/EpicLoot' or -Inspect 'Nextek/SpeedyPaths').

.PARAMETER Refresh
    Force re-downloading the Thunderstore package index.

.EXAMPLE
    .\search-mods.ps1 -Query "enchant" -Category "Gameplay" -MinDownloads 1000
    .\search-mods.ps1 -Category "Gameplay" -Sort Rating -Limit 15
    .\search-mods.ps1 -Author "Smoothbrain"
    .\search-mods.ps1 -Inspect "shudnal/StaminaExtended"
#>
[CmdletBinding()]
param (
    [Alias("q")]
    [string]$Query,

    [Alias("c")]
    [string]$Category,

    [Alias("m")]
    [int]$MinDownloads = 0,

    [Alias("a")]
    [string]$Author,

    [Alias("s")]
    [ValidateSet("Downloads", "Rating", "Updated", "Name")]
    [string]$Sort = "Downloads",

    [Alias("n")]
    [int]$Limit = 25,

    [Alias("i")]
    [string]$Inspect,

    [switch]$Refresh
)

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$dllPath = Join-Path $scriptDir "il-inspector\bin\Debug\net8.0\il-inspector.dll"

# Locate dotnet SDK
$dotnet = "dotnet"
$localDotnet = Join-Path $env:LocalAppData "Microsoft\dotnet\dotnet.exe"
if (Test-Path $localDotnet) {
    $dotnet = $localDotnet
}

# If inspect is specified, delegate to inspector
if ($Inspect) {
    & $dotnet $dllPath --inspect-mod $Inspect
    exit $LASTEXITCODE
}

# Build search args
$cliArgs = @("--search-mods")
if ($Query) { $cliArgs += $Query }
if ($Category) { $cliArgs += "--category", $Category }
if ($MinDownloads -gt 0) { $cliArgs += "--min-downloads", $MinDownloads.ToString() }
if ($Author) { $cliArgs += "--author", $Author }
if ($Sort) { $cliArgs += "--sort", $Sort }
if ($Limit -gt 0) { $cliArgs += "--limit", $Limit.ToString() }
if ($Refresh) { $cliArgs += "--refresh" }

& $dotnet $dllPath @cliArgs
exit $LASTEXITCODE
