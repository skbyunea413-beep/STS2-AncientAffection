# Multiplayer Manual Test Checklist

Use this checklist for the remaining multiplayer stability verification items in
`MULTIPLAYER_STABILITY_PLAN.md`.

## Preconditions

- Both players use the same Steam Workshop item: `3750930021`.
- Avoid a manual duplicate install at:
  `Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\AncientAffection`.
- Both players restart STS2 after Workshop updates finish.
- Before testing, run:

```powershell
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\Test-MultiplayerStabilityStatic.ps1'
```

Expected result: every row is `PASS`.

## Test 1: Affection Choice Does Not Black Screen

1. Start a real network multiplayer run with both players connected.
2. Enter an ancient event that has the Ancient Affection multiplayer affection
   option.
3. Player A chooses the affection option.
4. Confirm both clients return from the event normally.
5. Repeat once with Player B choosing an affection option if the run setup allows
   it.

Pass criteria:

- Neither client stays on a black screen.
- Neither client is stuck waiting for event completion.
- `godot.log` contains `[MultiplayerBond] sent local payload`.
- `godot.log` contains `[MultiplayerBond] applied remote payload`.

## Test 2: Reward Result Is Synchronized

Use the same affection choice from Test 1.

Pass criteria:

- Both clients agree on the rewarded relic shown/received for the choosing player.
- `godot.log` contains `[MultiplayerBond] sent applied ack`.
- `godot.log` contains `[MultiplayerBond] received applied ack`.
- `tools\Test-MultiplayerStabilityLog.ps1` reports `PASS` for
  `affection-choice-sync`.

## Test 3: Red Ascension Target Filter

1. In a run where a player owns `RedAscension`, enter combat.
2. Prefer a combat state with pets, Osty, or multiplayer player creatures if
   available.
3. Let combat start so Red Ascension can roll/apply its combat effect.

Pass criteria:

- True enemies receive Red Ascension effects.
- Osty, pets, player creatures, and non-enemy pseudo-creatures do not receive
  Red Ascension enemy buffs.
- `godot.log` contains `[RedAscension] target audit:`.
- The `selected=[...]` part of the target audit contains only `:selected`
  entries, no `INVALID_` entries.
- `tools\Test-MultiplayerStabilityLog.ps1` reports `PASS` for
  `red-ascension-targets`.

## Final Log Check

After the tests, run:

```powershell
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\Test-MultiplayerStabilityLog.ps1'
```

All rows must be `PASS` before the remaining manual verification items in
`MULTIPLAYER_STABILITY_PLAN.md` are checked off:

- `build-parity`
- `affection-choice-sync`
- `red-ascension-targets`
- `recent-aa-errors`
