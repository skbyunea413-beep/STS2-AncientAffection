param(
    [switch]$SkipExport,
    [switch]$InstallRuntime,

    [ValidateSet('stable', 'beta')]
    [string]$RuntimeBranch = 'beta',

    [ValidateSet('manual', 'workshop')]
    [string]$RuntimeTarget = 'manual',

    [string]$StableGameVersion = '0.107.1',
    [string]$BetaGameVersion = '0.114.0',
    [string]$StableSts2ReferenceDir = '',
    [string]$BetaSts2ReferenceDir = ''
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repo 'src\AncientAffection.csproj'
$godot = 'C:\megadot\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe'
$dll = Join-Path $repo 'src\.godot\mono\temp\bin\Release\AncientAffection.dll'
$manifest = Join-Path $repo 'src\AncientAffection.json'
$pck = Join-Path $repo 'dist\AncientAffection.pck'
$betaContent = Join-Path $repo 'workshop\content'
$stableContent = Join-Path $repo 'workshop_stable\content'
$files = @('AncientAffection.dll', 'AncientAffection.json', 'AncientAffection.pck')

if ($StableSts2ReferenceDir -eq '') {
    $StableSts2ReferenceDir = Join-Path $repo "refs\stable\$StableGameVersion"
}

if ($BetaSts2ReferenceDir -eq '') {
    $BetaSts2ReferenceDir = Join-Path $repo "refs\beta\$BetaGameVersion"
}

function Copy-Payload([string]$Destination) {
    New-Item -ItemType Directory -Force -Path $Destination | Out-Null

    Copy-Item -LiteralPath $dll -Destination (Join-Path $Destination 'AncientAffection.dll') -Force
    Copy-Item -LiteralPath $manifest -Destination (Join-Path $Destination 'AncientAffection.json') -Force
    Copy-Item -LiteralPath $pck -Destination (Join-Path $Destination 'AncientAffection.pck') -Force
}

function Show-Payload([string]$Label, [string]$Path) {
    foreach ($name in $files) {
        $file = Join-Path $Path $name
        $item = Get-Item -LiteralPath $file
        [pscustomobject]@{
            Set = $Label
            Path = $Path
            Name = $item.Name
            Length = $item.Length
            LastWriteTime = $item.LastWriteTime
            SHA256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $file).Hash
        }
    }
}

function Invoke-CheckedCommand([string]$Label, [scriptblock]$Command) {
    & $Command
    if ($LASTEXITCODE -ne 0) {
        throw "$Label failed with exit code $LASTEXITCODE."
    }
}

function Build-And-Copy([string]$Label, [string]$GameVersion, [string]$Destination, [string]$ReferenceDir) {
    if (-not (Test-Path -LiteralPath (Join-Path $ReferenceDir 'sts2.dll'))) {
        throw "$Label STS2 reference DLL not found: $(Join-Path $ReferenceDir 'sts2.dll')"
    }

    if (-not (Test-Path -LiteralPath (Join-Path $ReferenceDir '0Harmony.dll'))) {
        throw "$Label Harmony reference DLL not found: $(Join-Path $ReferenceDir '0Harmony.dll')"
    }

    Write-Host "Building $Label payload for STS2 $GameVersion"
    $buildArgs = @(
        'build',
        $project,
        '-c',
        'Release',
        "-p:Sts2GameVersion=$GameVersion"
    )

    if ($ReferenceDir -ne '') {
        $buildArgs += "-p:Sts2ReferenceDir=$ReferenceDir"
    }

    Invoke-CheckedCommand "dotnet build $Label" { dotnet @buildArgs }
    Copy-Payload $Destination
}

if (-not $SkipExport) {
    Invoke-CheckedCommand 'Godot PCK export' {
        & $godot --headless --path (Join-Path $repo 'src') --export-pack BasicExport $pck
    }
}

if (-not (Test-Path -LiteralPath $pck)) {
    throw "PCK not found: $pck. Run without -SkipExport or export the PCK first."
}

Build-And-Copy 'beta/current' $BetaGameVersion $betaContent $BetaSts2ReferenceDir
Build-And-Copy 'stable' $StableGameVersion $stableContent $StableSts2ReferenceDir

if ($InstallRuntime) {
    & (Join-Path $PSScriptRoot 'switch_runtime.ps1') $RuntimeBranch -Target $RuntimeTarget
}

Show-Payload 'beta-source' $betaContent
Show-Payload 'stable-source' $stableContent
