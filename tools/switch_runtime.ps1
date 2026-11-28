param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet('stable', 'beta', 'remove', 'status')]
    [string]$Mode,

    [ValidateSet('manual', 'workshop')]
    [string]$Target = 'manual'
)

$ErrorActionPreference = 'Stop'

& (Join-Path $PSScriptRoot 'switch_workshop_runtime.ps1') $Mode -Target $Target
