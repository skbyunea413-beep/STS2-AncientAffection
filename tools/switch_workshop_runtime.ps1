param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet('stable', 'beta', 'remove', 'status')]
    [string]$Mode,

    [ValidateSet('manual', 'workshop')]
    [string]$Target = 'manual'
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$subscribed = 'Y:\SteamLibrary\steamapps\workshop\content\2868840\3750930021'
$manual = 'Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\AncientAffection'
$backupRoot = Join-Path $repo 'runtime_swaps\backups'
$files = @('AncientAffection.dll', 'AncientAffection.json', 'AncientAffection.pck')

function Get-ContentPath([string]$mode) {
    if ($mode -eq 'stable') {
        return Join-Path $repo 'workshop_stable\content'
    }

    return Join-Path $repo 'workshop\content'
}

function Get-RuntimePath([string]$target) {
    if ($target -eq 'workshop') {
        return $subscribed
    }

    return $manual
}

function Show-Set([string]$label, [string]$path) {
    if (-not (Test-Path -LiteralPath $path)) {
        [pscustomobject]@{
            Set = $label
            Path = $path
            Name = '<missing folder>'
            Length = $null
            LastWriteTime = $null
            SHA256 = $null
        }
        return
    }

    foreach ($name in $files) {
        $file = Join-Path $path $name
        if (Test-Path -LiteralPath $file) {
            $item = Get-Item -LiteralPath $file
            [pscustomobject]@{
                Set = $label
                Path = $path
                Name = $item.Name
                Length = $item.Length
                LastWriteTime = $item.LastWriteTime
                SHA256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash
            }
        }
        else {
            [pscustomobject]@{
                Set = $label
                Path = $path
                Name = $name
                Length = $null
                LastWriteTime = $null
                SHA256 = '<missing file>'
            }
        }
    }
}

if ($Mode -eq 'status') {
    Show-Set 'runtime-manual' $manual
    Show-Set 'runtime-workshop' $subscribed
    Show-Set 'stable-source' (Get-ContentPath 'stable')
    Show-Set 'beta-source' (Get-ContentPath 'beta')
    return
}

$runtime = Get-RuntimePath $Target
New-Item -ItemType Directory -Force -Path $runtime | Out-Null

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backup = Join-Path $backupRoot "$stamp-$Target-before-$Mode"
New-Item -ItemType Directory -Force -Path $backup | Out-Null

foreach ($name in $files) {
    $runtimeFile = Join-Path $runtime $name
    if (Test-Path -LiteralPath $runtimeFile) {
        Copy-Item -LiteralPath $runtimeFile -Destination (Join-Path $backup $name) -Force
    }
}

if ($Mode -eq 'remove') {
    foreach ($name in $files) {
        $runtimeFile = Join-Path $runtime $name
        if (Test-Path -LiteralPath $runtimeFile) {
            Remove-Item -LiteralPath $runtimeFile -Force
        }
    }

    Show-Set "runtime-$Target-removed" $runtime
    return
}

$source = Get-ContentPath $Mode
if (-not (Test-Path -LiteralPath $source)) {
    throw "Source folder not found: $source"
}

foreach ($name in $files) {
    $sourceFile = Join-Path $source $name
    if (-not (Test-Path -LiteralPath $sourceFile)) {
        throw "Source file not found: $sourceFile"
    }
}

foreach ($name in $files) {
    Copy-Item -LiteralPath (Join-Path $source $name) -Destination (Join-Path $runtime $name) -Force
}

Show-Set "runtime-$Target-$Mode" $runtime
