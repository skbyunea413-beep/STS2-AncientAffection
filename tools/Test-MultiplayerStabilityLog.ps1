param(
    [string]$LogPath = "$env:APPDATA\SlayTheSpire2\logs\godot.log"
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

if (-not (Test-Path -LiteralPath $LogPath)) {
    New-Result -Name 'log-file' -Status 'FAIL' -Detail "Missing log file: $LogPath"
    exit 2
}

$lines = Get-Content -LiteralPath $LogPath
$aaLines = $lines | Where-Object {
    $_ -match '\[MultiplayerBond\]' -or
    $_ -match '\[Compatibility\]' -or
    $_ -match '\[RedAscension\]'
}

$results = New-Object System.Collections.Generic.List[object]

$startup = $aaLines | Where-Object { $_ -match '\[Compatibility\] AncientAffection startup' }
$signatureSent = $aaLines | Where-Object { $_ -match '\[Compatibility\] sent multiplayer signature' }
$signatureMatch = $aaLines | Where-Object { $_ -match '\[Compatibility\] multiplayer signature matches' }
$signatureMismatch = $aaLines | Where-Object { $_ -match 'AncientAffection build mismatch detected' }

if ($signatureMismatch.Count -gt 0) {
    $results.Add((New-Result 'build-parity' 'FAIL' ($signatureMismatch[-1])))
} elseif ($signatureSent.Count -gt 0 -or $signatureMatch.Count -gt 0) {
    $results.Add((New-Result 'build-parity' 'PASS' 'Compatibility signature was exchanged without mismatch logs.'))
} elseif ($startup.Count -gt 0) {
    $results.Add((New-Result 'build-parity' 'MISSING' 'Startup signature exists, but no multiplayer signature exchange was logged.'))
} else {
    $results.Add((New-Result 'build-parity' 'MISSING' 'No AncientAffection compatibility startup log found.'))
}

$reserved = $aaLines | Where-Object { $_ -match '\[MultiplayerBond\] reserved choice' }
$sentPayload = $aaLines | Where-Object { $_ -match '\[MultiplayerBond\] sent local payload' }
$remotePayload = $aaLines | Where-Object { $_ -match '\[MultiplayerBond\] applied remote payload' }
$sentAck = $aaLines | Where-Object { $_ -match '\[MultiplayerBond\] sent applied ack' }
$receivedAck = $aaLines | Where-Object { $_ -match '\[MultiplayerBond\] received applied ack' }
$bondFailures = $aaLines | Where-Object {
    $_ -match '\[MultiplayerBond\]' -and
    ($_ -match 'failed' -or $_ -match 'mismatch' -or $_ -match 'falling back')
}

if ($bondFailures.Count -gt 0) {
    $results.Add((New-Result 'affection-choice-sync' 'FAIL' ($bondFailures[-1])))
} elseif ($sentPayload.Count -gt 0 -and $remotePayload.Count -gt 0 -and $sentAck.Count -gt 0 -and $receivedAck.Count -gt 0) {
    $results.Add((New-Result 'affection-choice-sync' 'PASS' 'Payload and applied acknowledgement logs are present.'))
} elseif ($reserved.Count -gt 0 -or $sentPayload.Count -gt 0 -or $remotePayload.Count -gt 0) {
    $results.Add((New-Result 'affection-choice-sync' 'MISSING' "Partial logs: reserved=$($reserved.Count), sentPayload=$($sentPayload.Count), remotePayload=$($remotePayload.Count), sentAck=$($sentAck.Count), receivedAck=$($receivedAck.Count)."))
} else {
    $results.Add((New-Result 'affection-choice-sync' 'MISSING' 'No multiplayer affection choice logs found.'))
}

$targetAudits = $aaLines | Where-Object { $_ -match '\[RedAscension\] target audit:' }
$combatRolls = $aaLines | Where-Object { $_ -match '\[RedAscension\] combat roll:' }
$duplicateSkips = $aaLines | Where-Object { $_ -match '\[RedAscension\] skipped duplicate combat start effects' }
$badAudit = $targetAudits | Where-Object {
    $_ -match 'selected=\[[^\]]*INVALID_'
}

if ($badAudit.Count -gt 0) {
    $results.Add((New-Result 'red-ascension-targets' 'FAIL' ($badAudit[-1])))
} elseif ($targetAudits.Count -gt 0 -and $combatRolls.Count -gt 0) {
    $results.Add((New-Result 'red-ascension-targets' 'PASS' "Target audit and combat roll logs are present. duplicateSkips=$($duplicateSkips.Count)."))
} elseif ($targetAudits.Count -gt 0) {
    $results.Add((New-Result 'red-ascension-targets' 'MISSING' 'Target audit exists, but no combat roll log was found.'))
} else {
    $results.Add((New-Result 'red-ascension-targets' 'MISSING' 'No Red Ascension target audit logs found.'))
}

$recentRelevantErrors = $lines | Select-Object -Last 1200 | Where-Object {
    ($_ -match 'ERROR:' -or $_ -match 'Exception') -and
    ($_ -match 'AncientAffection' -or $_ -match 'MultiplayerBond' -or $_ -match 'RedAscension')
}

if ($recentRelevantErrors.Count -gt 0) {
    $results.Add((New-Result 'recent-aa-errors' 'FAIL' ($recentRelevantErrors[-1])))
} else {
    $results.Add((New-Result 'recent-aa-errors' 'PASS' 'No recent AncientAffection-specific errors in the last 1200 log lines.'))
}

$results | Format-Table -AutoSize

if (($results | Where-Object Status -eq 'FAIL').Count -gt 0) {
    exit 1
}

if (($results | Where-Object Status -eq 'MISSING').Count -gt 0) {
    exit 3
}

exit 0
