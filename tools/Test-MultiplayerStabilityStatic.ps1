param(
    [string]$Repo = (Split-Path -Parent $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'

function New-Result {
    param(
        [string]$Name,
        [string]$Status,
        [string]$Detail
    )

    [pscustomobject]@{
        Name = $Name
        Status = $Status
        Detail = $Detail
    }
}

function Read-RepoFile {
    param([string]$RelativePath)

    $path = Join-Path $Repo $RelativePath
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Missing required file: $RelativePath"
    }

    Get-Content -LiteralPath $path -Raw
}

function Assert-ContainsAll {
    param(
        [string]$Name,
        [string]$Text,
        [string[]]$Patterns
    )

    $missing = @()
    foreach ($pattern in $Patterns) {
        if ($Text -notmatch $pattern) {
            $missing += $pattern
        }
    }

    if ($missing.Count -gt 0) {
        return New-Result -Name $Name -Status 'FAIL' -Detail ("Missing: " + ($missing -join ', '))
    }

    New-Result -Name $Name -Status 'PASS' -Detail 'All required patterns found.'
}

$results = New-Object System.Collections.Generic.List[object]

$optionFactory = Read-RepoFile 'src\AncientAffectionCode\Ancients\AncientAffectionOptionFactory.cs'
$choiceCodec = Read-RepoFile 'src\AncientAffectionCode\AncientAffectionChoiceCodec.cs'
$diagnostics = Read-RepoFile 'src\AncientAffectionCode\AncientAffectionDiagnostics.cs'
$redRelics = Read-RepoFile 'src\AncientAffectionCode\Relics\RedAncientRelics.cs'
$relicChoicePatch = Read-RepoFile 'src\AncientAffectionCode\Patches\AncientAffectionRelicChoicePatch.cs'
$multiplayer = Read-RepoFile 'src\AncientAffectionCode\AncientAffectionMultiplayer.cs'

$allCode = Get-ChildItem -LiteralPath (Join-Path $Repo 'src\AncientAffectionCode') -Filter '*.cs' -Recurse |
    ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw }
$allCodeText = $allCode -join "`n"

if ($allCodeText -match 'Random\.Shared') {
    $results.Add((New-Result 'no-random-shared' 'FAIL' 'Random.Shared is still present in AncientAffectionCode.'))
} else {
    $results.Add((New-Result 'no-random-shared' 'PASS' 'Random.Shared was not found in AncientAffectionCode.'))
}

$results.Add((Assert-ContainsAll 'choice-codec-payload' $choiceCodec @(
    'CreateBondReward',
    'TryDecodeBondReward',
    'CreateBondAppliedAck',
    'TryDecodeBondAppliedAck',
    'CandidateRelicIds',
    'SelectedIndex',
    'AffectionGain'
)))

$results.Add((Assert-ContainsAll 'bond-sync-flow' $optionFactory @(
    'ReserveChoiceId',
    'WaitForRemoteChoice',
    'SyncLocalChoice',
    'CreateBondReward',
    'TryDecodeBondReward',
    'CreateBondAppliedAck',
    'TryDecodeBondAppliedAck',
    'CreateBondRewardSelection',
    'SortRewardCandidates'
)))

$results.Add((Assert-ContainsAll 'compatibility-signature' $diagnostics @(
    'EnsureMultiplayerSignatureSent',
    'CompatibilitySignatureMessage',
    'AncientAffection build mismatch detected',
    'DllHash',
    'ManifestHash',
    'PckHash',
    'ManifestVersion'
)))

$results.Add((Assert-ContainsAll 'compatibility-call-sites' ($optionFactory + "`n" + $relicChoicePatch) @(
    'EnsureMultiplayerSignatureSent'
)))

$results.Add((Assert-ContainsAll 'stable-player-key' $multiplayer @(
    'StablePlayerKey',
    'net:\{player\.NetId\}',
    'GetPlayerSlotIndex',
    'NetworkMode'
)))

$results.Add((Assert-ContainsAll 'red-ascension-filtering' $redRelics @(
    'SavedAppliedCombatLocation',
    'SavedAppliedCombatChoice',
    'SavedAppliedEnemyCombatIds',
    'LogCombatTargetAudit',
    'AscensionSelectionStatus',
    'INVALID_',
    '!creature\.IsPlayer',
    '!creature\.IsPet',
    'creature\.PetOwner == null',
    'creature\.Monster is not Osty'
)))

$results.Add((Assert-ContainsAll 'red-ascension-determinism' $redRelics @(
    'BuildCombatLocationKey',
    'red_ascension_combat_power',
    'CombatPowerRoll',
    'OrderBy\(enemy => enemy\.CombatId',
    'IsBossCombat',
    'CombatPowerChoice\.ReaperForm'
)))

$results | Format-Table -AutoSize

if (($results | Where-Object Status -eq 'FAIL').Count -gt 0) {
    exit 1
}

exit 0
