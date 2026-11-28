param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet('stable', 'beta')]
    [string]$Branch,

    [string]$Version = '',
    [string]$Sts2Root = 'Y:\SteamLibrary\steamapps\common\Slay the Spire 2'
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$releaseInfo = Join-Path $Sts2Root 'release_info.json'
$source = Join-Path $Sts2Root 'data_sts2_windows_x86_64'

if ($Version -eq '') {
    if (-not (Test-Path -LiteralPath $releaseInfo)) {
        throw "release_info.json not found: $releaseInfo"
    }

    $json = Get-Content -Raw -LiteralPath $releaseInfo | ConvertFrom-Json
    $Version = [string]$json.version
    if ($Version.StartsWith('v')) {
        $Version = $Version.Substring(1)
    }
}

$destination = Join-Path $repo "refs\$Branch\$Version"
New-Item -ItemType Directory -Force -Path $destination | Out-Null

foreach ($name in @('sts2.dll', '0Harmony.dll')) {
    $sourceFile = Join-Path $source $name
    if (-not (Test-Path -LiteralPath $sourceFile)) {
        throw "Reference source file not found: $sourceFile"
    }

    Copy-Item -LiteralPath $sourceFile -Destination (Join-Path $destination $name) -Force
}

Get-ChildItem -LiteralPath $destination |
    Select-Object DirectoryName, Name, Length, LastWriteTime
