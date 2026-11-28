param(
    [switch]$SkipExport,
    [switch]$InstallRuntime,

    [ValidateSet('manual', 'workshop')]
    [string]$RuntimeTarget = 'manual'
)

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repo 'src\AncientAffection.csproj'
$godot = 'C:\megadot\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe'
$content = Join-Path $repo 'workshop\content'
$dll = Join-Path $repo 'src\.godot\mono\temp\bin\Release\AncientAffection.dll'
$manifest = Join-Path $repo 'src\AncientAffection.json'
$pck = Join-Path $repo 'dist\AncientAffection.pck'

dotnet build $project -c Release

if (-not $SkipExport) {
    & $godot --headless --path (Join-Path $repo 'src') --export-pack BasicExport $pck
}

New-Item -ItemType Directory -Force -Path $content | Out-Null

Copy-Item -LiteralPath $dll -Destination (Join-Path $content 'AncientAffection.dll') -Force
Copy-Item -LiteralPath $manifest -Destination (Join-Path $content 'AncientAffection.json') -Force
Copy-Item -LiteralPath $pck -Destination (Join-Path $content 'AncientAffection.pck') -Force

if ($InstallRuntime) {
    & (Join-Path $PSScriptRoot 'switch_runtime.ps1') beta -Target $RuntimeTarget
}

Get-ChildItem -LiteralPath $content -Filter 'AncientAffection.*' |
    Select-Object DirectoryName, Name, Length, LastWriteTime
