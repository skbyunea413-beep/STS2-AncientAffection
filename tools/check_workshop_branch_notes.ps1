$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$checks = @(
    @{
        Label = 'beta/current'
        Path = Join-Path $repo 'workshop\workshop.json'
        Prefix = '[BETA]'
    },
    @{
        Label = 'stable/normal'
        Path = Join-Path $repo 'workshop_stable\workshop.json'
        Prefix = '[STABLE]'
    }
)

foreach ($check in $checks) {
    if (-not (Test-Path -LiteralPath $check.Path)) {
        throw "Missing workshop metadata for $($check.Label): $($check.Path)"
    }

    $json = Get-Content -Raw -LiteralPath $check.Path | ConvertFrom-Json
    $note = [string]$json.changeNote
    if (-not $note.StartsWith($check.Prefix)) {
        throw "$($check.Label) changeNote must start with $($check.Prefix): $note"
    }

    [pscustomobject]@{
        Branch = $check.Label
        Prefix = $check.Prefix
        ChangeNote = $note
        Path = $check.Path
    }
}
