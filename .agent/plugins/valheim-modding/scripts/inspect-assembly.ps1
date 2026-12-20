<#
.SYNOPSIS
    Inspects Valheim game assemblies (assembly_valheim.dll) offline using Mono.Cecil.

.DESCRIPTION
    Autonomous static analysis and CIL inspection helper for Valheim modding.
    Decompiles type signatures, members, IL bytecode with opcodes/operands, and
    performs call-graph or field-access searches across the entire assembly without
    launching the game or attaching a debugger.

.PARAMETER Type
    Target class/struct/enum name (e.g., Attack, Humanoid, HitData, SEMan).

.PARAMETER Method
    Specific method name to disassemble into CIL bytecode or decompile into C# (e.g., DoMeleeAttack, ModifyDamage).

.PARAMETER Decompile
    Decompile the target Type or Method into C# source code using ICSharpCode.Decompiler instead of raw CIL opcodes.

.PARAMETER CallsTo
    Search across game assemblies for all method calls containing this string.

.PARAMETER FieldAccess
    Search across game assemblies for all reads (ldfld, ldsfld) or writes (stfld, stsfld) to this field.

.PARAMETER WhoPatches
    Query the embedded Top-100 Thunderstore patch database for mods that patch a target method, mod name, or functional system (e.g. 'Player.ConsumeResources' or 'system:crafting payment').

.PARAMETER Systems
    List all 24 functional Valheim game systems and their constituent methods.

.PARAMETER AuditMod
    Run an offline static CIL bytecode audit against a compiled mod DLL to catch Valheim engine traps.

.PARAMETER Quiet
    When used with -AuditMod, prints a single summary line if 0 problems and 0 warnings are found.

.PARAMETER InspectMod
    Inspect a Thunderstore mod or local DLL: discovers Harmony patches, RPCs, custom components, and performs an architectural safety audit.

.PARAMETER SearchMods
    Search Thunderstore packages by keyword.

.PARAMETER Assembly
    Optional custom path to assembly_valheim.dll or a target mod DLL. Defaults to standard Steam install.

.PARAMETER Rebuild
    Force rebuilding the il-inspector tool before executing.

.EXAMPLE
    .\inspect-assembly.ps1 -Type InventoryGui -Method DoCrafting -Decompile
    .\inspect-assembly.ps1 -Type Attack -Method DoMeleeAttack
    .\inspect-assembly.ps1 -Type ZInput -Decompile
    .\inspect-assembly.ps1 -CallsTo ModifyDamage
    .\inspect-assembly.ps1 -FieldAccess m_currentAttackCainLevel
    .\inspect-assembly.ps1 -WhoPatches Character.RPC_Damage
    .\inspect-assembly.ps1 -AuditMod "C:\path\to\MyMod.dll"
#>
[CmdletBinding()]
param (
    [Alias("t")]
    [string]$Type,

    [Alias("m")]
    [string]$Method,

    [Alias("d")]
    [switch]$Decompile,

    [Alias("c")]
    [string]$CallsTo,

    [Alias("f")]
    [string]$FieldAccess,

    [Alias("w")]
    [string]$WhoPatches,

    [Alias("s")]
    [switch]$Systems,

    [Alias("u")]
    [string]$AuditMod,

    [Alias("q")]
    [switch]$Quiet,

    [Alias("a")]
    [string]$Assembly,

    [string]$Thunderstore,

    [Alias("i")]
    [string]$InspectMod,

    [string]$SearchMods,

    [switch]$Rebuild
)

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectDir = Join-Path $scriptDir "il-inspector"
$projectFile = Join-Path $projectDir "il-inspector.csproj"
$dllPath = Join-Path $projectDir "bin\Debug\net8.0\il-inspector.dll"

# Locate dotnet executable with SDK support
$dotnet = "dotnet"
$localDotnet = Join-Path $env:LocalAppData "Microsoft\dotnet\dotnet.exe"
if (Test-Path $localDotnet) {
    $dotnet = $localDotnet
}

# Build if DLL does not exist or rebuild requested
if ($Rebuild -or !(Test-Path $dllPath)) {
    Write-Host "[IL-Inspector] Building inspector tool..." -ForegroundColor Cyan
    & $dotnet build $projectFile -v q --nologo
    if ($LASTEXITCODE -ne 0) {
        Write-Error "[IL-Inspector] Build failed. Ensure .NET SDK is installed."
        exit $LASTEXITCODE
    }
}

if ($InspectMod) {
    & $dotnet $dllPath --inspect-mod $InspectMod
    exit $LASTEXITCODE
}

if ($SearchMods) {
    & $dotnet $dllPath --search-mods $SearchMods
    exit $LASTEXITCODE
}

# If -Thunderstore <Author/ModName> is specified, download/cache from Thunderstore index and resolve primary DLL
if ($Thunderstore) {
    $cleanSlug = $Thunderstore.Trim('/').Replace('https://thunderstore.io/c/valheim/p/', '').Replace('https://valheim.hexium.gg/mods/', '')
    $parts = $cleanSlug -split '[/-]'
    if ($parts.Count -lt 2) {
        Write-Error "Invalid -Thunderstore format '$Thunderstore'. Expected 'Author/ModName'."
        exit 1
    }
    $tsAuthor = $parts[0]
    $tsMod = $parts[1]
    $cacheRoot = Join-Path $env:TEMP "valheim-thunderstore-cache\$tsAuthor-$tsMod"
    if (!(Test-Path $cacheRoot)) {
        & $dotnet $dllPath --inspect-mod "$tsAuthor/$tsMod"
    }
    $modDlls = Get-ChildItem -Path $cacheRoot -Recurse -Filter "*.dll" | Where-Object { $_.Name -notmatch "^(0Harmony|BepInEx|Mono\.|System\.|Unity|Newtonsoft|YamlDotNet|ServerSync)" }
    if ($modDlls.Count -eq 0) {
        $modDlls = Get-ChildItem -Path $cacheRoot -Recurse -Filter "*.dll"
    }
    if ($modDlls.Count -eq 0) {
        Write-Error "No DLL found inside Thunderstore package $tsAuthor/$tsMod."
        exit 1
    }
    $Assembly = $modDlls[0].FullName
    Write-Host "[Thunderstore] Resolved DLL: $Assembly" -ForegroundColor DarkGray
}

# Build argument array
$cliArgs = @()
if ($Type) { $cliArgs += "--type", $Type }
if ($Method) { $cliArgs += "--method", $Method }
if ($Decompile) { $cliArgs += "--decompile" }
if ($CallsTo) { $cliArgs += "--calls-to", $CallsTo }
if ($FieldAccess) { $cliArgs += "--field-access", $FieldAccess }
if ($WhoPatches) { $cliArgs += "--who-patches", $WhoPatches }
if ($Systems) { $cliArgs += "--systems" }
if ($AuditMod) { $cliArgs += "--audit-mod", $AuditMod }
if ($Quiet) { $cliArgs += "--quiet" }
if ($Assembly) { $cliArgs += "--assembly", $Assembly }

if ($cliArgs.Count -eq 0) {
    & $dotnet $dllPath --help
    exit 0
}

& $dotnet $dllPath @cliArgs
exit $LASTEXITCODE
