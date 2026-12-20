# PostToolUse Hook: Record mods whose .cs or .csproj files were edited by this conversation
$ErrorActionPreference = 'Stop'

function Exit-Allow {
    Write-Output '{}'
    exit 0
}

try {
    $rawInput = if ([Console]::IsInputRedirected) { [Console]::In.ReadToEnd() } else { '' }
    if ([string]::IsNullOrWhiteSpace($rawInput)) {
        Exit-Allow
    }

    $payload = $rawInput | ConvertFrom-Json
    if ($null -eq $payload) {
        Exit-Allow
    }

    if ($payload.PSObject.Properties['error'] -and -not [string]::IsNullOrWhiteSpace([string]$payload.error)) {
        Exit-Allow
    }

    $argsObj = $null
    if ($payload.PSObject.Properties['toolCall'] -and $null -ne $payload.toolCall -and $payload.toolCall.PSObject.Properties['args']) {
        $argsObj = $payload.toolCall.args
    }
    if ($null -eq $argsObj) {
        Exit-Allow
    }

    $editedPath = $null
    foreach ($propName in @('Path', 'TargetFile', 'FilePath', 'path')) {
        $prop = $argsObj.PSObject.Properties | Where-Object { $_.Name -ieq $propName } | Select-Object -First 1
        if ($null -ne $prop -and -not [string]::IsNullOrWhiteSpace([string]$prop.Value)) {
            $editedPath = [string]$prop.Value
            break
        }
    }

    if ([string]::IsNullOrWhiteSpace($editedPath)) {
        Exit-Allow
    }

    if ($editedPath -notmatch '\.(cs|csproj)$') {
        Exit-Allow
    }

    $workspaceRoot = (Resolve-Path "$PSScriptRoot\..\..").Path

    $normalizedRoot = [System.IO.Path]::GetFullPath($workspaceRoot).TrimEnd('\', '/')
    $normalizedFile = [System.IO.Path]::GetFullPath($editedPath)

    if (-not $normalizedFile.StartsWith($normalizedRoot + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase)) {
        Exit-Allow
    }

    $relative = $normalizedFile.Substring($normalizedRoot.Length + 1)
    $segments = $relative -split '[\\/]', 3
    if ($segments.Count -lt 2 -or $segments[0] -ine 'mods') {
        Exit-Allow
    }
    $firstSegment = $segments[1]
    if ([string]::IsNullOrWhiteSpace($firstSegment)) {
        Exit-Allow
    }

    $modBuildScript = Join-Path (Join-Path (Join-Path $normalizedRoot 'mods') $firstSegment) "build.ps1"
    if (-not (Test-Path $modBuildScript)) {
        Exit-Allow
    }

    $trackingFile = $null
    if ($payload.PSObject.Properties['artifactDirectoryPath'] -and -not [string]::IsNullOrWhiteSpace([string]$payload.artifactDirectoryPath)) {
        $trackingFile = Join-Path ([string]$payload.artifactDirectoryPath) "scratch\.touched_mods.json"
    } elseif ($payload.PSObject.Properties['conversationId'] -and -not [string]::IsNullOrWhiteSpace([string]$payload.conversationId)) {
        $trackingFile = Join-Path $env:TEMP ("antigravity_hooks\" + [string]$payload.conversationId + "\touched_mods.json")
    } else {
        Exit-Allow
    }

    $trackingDir = [System.IO.Path]::GetDirectoryName($trackingFile)
    if (-not (Test-Path $trackingDir)) {
        New-Item -ItemType Directory -Path $trackingDir -Force | Out-Null
    }

    $mods = New-Object 'System.Collections.Generic.List[string]'
    if (Test-Path $trackingFile) {
        $existingRaw = [System.IO.File]::ReadAllText($trackingFile, [System.Text.Encoding]::UTF8)
        if (-not [string]::IsNullOrWhiteSpace($existingRaw)) {
            $parsed = $existingRaw | ConvertFrom-Json
            if ($parsed -is [string]) {
                if (-not [string]::IsNullOrWhiteSpace($parsed)) {
                    [void]$mods.Add($parsed)
                }
            } elseif ($parsed -is [System.Collections.IEnumerable]) {
                foreach ($item in $parsed) {
                    $s = [string]$item
                    if (-not [string]::IsNullOrWhiteSpace($s)) {
                        [void]$mods.Add($s)
                    }
                }
            }
        }
    }

    $alreadyPresent = $false
    foreach ($m in $mods) {
        if ([string]::Equals($m, $firstSegment, [System.StringComparison]::OrdinalIgnoreCase)) {
            $alreadyPresent = $true
            break
        }
    }

    if (-not $alreadyPresent) {
        [void]$mods.Add($firstSegment)
        $json = ConvertTo-Json -InputObject @($mods.ToArray()) -Compress
        [System.IO.File]::WriteAllText($trackingFile, $json, [System.Text.Encoding]::UTF8)
    }

    Exit-Allow
} catch {
    Exit-Allow
}
