# Multiplayer Stability Plan

This document tracks the Ancient Affection multiplayer stability work. Update the
checkboxes as each item is implemented and verified.

## Goal

Make Ancient Affection choices, relic rewards, and combat-side effects stable in
network multiplayer, using the HextechRunes patterns as a reference:

- deterministic choice/reward generation;
- explicit synchronization for multiplayer decisions;
- stable player identity keys;
- saved or reconstructible transient state;
- clear diagnostics when players run incompatible builds.

## Current Findings

- `AncientAffectionOptionFactory.OnBondChosen` gives the affection relic directly
  in multiplayer. It uses seeded RNG, but the chosen reward and affection gain are
  not encoded in a network payload.
- `AncientAffectionRelicChoicePatch.UpgradeMultiplayerRelicOptions` already has a
  host plan path through `AncientAffectionMultiplayerOptionPlan`, but clients can
  render preserved options before the host plan arrives.
- `AncientAffectionSeededRng` is run/location based. Normal affection bond
  rewards now sort candidate pools, select by index, and encode the selected
  result into a `PlayerChoiceResult` payload for future network sync.
- `RedAscension` filters out players, pets, Osty, and non-enemy pseudo-creatures.
  Its per-combat power is now rolled into an auditable `CombatPowerRoll` result
  containing the chosen power, location, room type, boss flag, and enemy IDs.
- `RedAscension` stores the last applied combat location, chosen power, and enemy
  combat IDs with `SavedProperty`, then skips duplicate combat-start application
  for the same saved combat key.
- `RedAscension` now logs a combat target audit with selected targets and excluded
  creatures plus exclusion reasons, so the Osty/pet manual smoke test can be
  verified from `godot.log`.
- `tools/Test-MultiplayerStabilityLog.ps1` checks `godot.log` for multiplayer
  compatibility exchange, affection payload/ack logs, Red Ascension target audit
  logs, and recent AncientAffection-specific errors.
- `tools/Test-MultiplayerStabilityStatic.ps1` checks source invariants for the
  multiplayer payload/ack flow, compatibility signature exchange, stable player
  keys, Red Ascension target filtering, saved combat markers, and deterministic
  combat-roll selection.
- `docs/MULTIPLAYER_MANUAL_TEST_CHECKLIST.md` defines the manual network test
  steps and the exact log evidence needed before the remaining manual checks can
  be marked complete.
- `Random.Shared` has been removed from AncientAffection code paths found by
  search. Cosmetic dialogue randomization now uses `AncientAffectionSeededRng`.

## Checklist

### Phase 1: Design and Guardrails

- [x] Create this plan document before further implementation.
- [x] Add a small multiplayer design note to `PROJECT.md` or the main project
  documentation after implementation choices settle.
- [x] Define one stable player key helper: prefer `net:{NetId}`, fall back to
  `slot:{RunState.GetPlayerSlotIndex(player)}` when NetId is unavailable.
- [x] Define one stable model-id list codec or result payload format for affection
  choices. It should encode model IDs, selected index, affection gain, and choice
  kind.

### Phase 2: Deterministic Reward Core

- [x] Replace affection bond reward selection with a deterministic helper that
  sorts candidate relics by canonical `ModelId` before choosing.
- [x] Ensure the helper includes stable salt parts: run seed, act/floor/location,
  ancient key, player key, affection before choice, and choice kind.
- [x] Add logging for the selected reward:
  `ancient`, `player`, `affection`, `candidate count`, `selected relic`, `tier`.
- [x] Audit remaining `Random.Shared` use and move multiplayer-relevant cases to
  `AncientAffectionSeededRng` or a stable hash helper.

### Phase 3: Multiplayer Choice Synchronization

- [x] Implement a compact affection choice payload:
  `magic`, `version`, `choiceKind`, `ancientKey`, `selectedRelicId`,
  `affectionGain`, `affectionBefore`, `choiceOrdinal/signature`.
- [x] Use `PlayerChoiceSynchronizer` for network multiplayer affection choices
  where possible, following HextechRunes' wait/send/fallback pattern.
- [x] For the local player's affection choice, send the payload after selection.
- [x] For remote player affection choices, wait for the payload and apply the
  encoded result rather than locally rerolling.
- [x] Add an "applied" acknowledgement or equivalent guard before closing the
  shared ancient event flow.
- [x] Keep single-player and fake/local multiplayer behavior unchanged.

### Phase 4: Existing Relic Option Upgrade Plan

- [x] Decide whether `AncientAffectionMultiplayerOptionPlan` should remain custom
  message based or move to `PlayerChoiceSynchronizer`.
- [x] Prevent clients from permanently showing unupgraded relic options when a host
  plan is still in flight.
- [x] Make host/client fallback explicit in logs, including signature and player key.
- [x] Ensure option signatures include the full ordered relic option pool, locked
  state, proceed state, and ancient key.

### Phase 5: Combat State Stability

- [x] Extract Red Ascension combat-roll state into a named deterministic result:
  chosen power kind plus affected enemy IDs.
- [x] Ensure enemy targeting filters exclude players, pets, Osty, and structural
  non-enemy pseudo-creatures.
- [x] Log chosen Red Ascension power per combat with run location and enemy IDs.
- [x] Consider persisting Red Ascension combat choice if STS2 save/load can resume
  mid-combat with relic state intact.

### Phase 6: Diagnostics and Compatibility

- [x] Add multiplayer diagnostic logs for:
  local/remote player key, network mode, affection choice payload, reward result.
- [x] Add a network compatibility signature log with DLL/PCK/manifest short hashes.
- [x] If feasible, detect obvious AncientAffection build mismatch and log an
  actionable warning.
- [x] Document Workshop parity checks for multiplayer reports:
  subscribed folder path, manifest version, dependencies, and branch target.

### Phase 7: Verification

- [x] `dotnet build src/AncientAffection.csproj -c Release` succeeds for beta.
- [x] `dotnet build src/AncientAffection.csproj -c Release -p:Sts2GameVersion=0.107.1`
  succeeds for stable.
- [x] Search confirms no multiplayer-affecting `Random.Shared` remains.
- [x] Search confirms affection choice reward application goes through the new
  deterministic/synchronized path.
- [x] `tools/Test-MultiplayerStabilityStatic.ps1` passes.
- [ ] Manual multiplayer smoke test:
  both players can choose affection options without black screen.
- [ ] Manual multiplayer smoke test:
  both players see/receive the same encoded reward result for the choosing player.
- [ ] Manual combat smoke test:
  Red Ascension does not buff Osty/pets and still buffs true enemies.

Run `tools/Test-MultiplayerStabilityStatic.ps1` before manual testing. Follow
`docs/MULTIPLAYER_MANUAL_TEST_CHECKLIST.md`, then run
`tools/Test-MultiplayerStabilityLog.ps1` after the manual multiplayer smoke test.
The log script should report `PASS` for `build-parity`, `affection-choice-sync`,
`red-ascension-targets`, and `recent-aa-errors` before the manual checks are
marked complete.

## Implementation Order

1. Build stable identity and deterministic reward helpers.
2. Route normal affection bond rewards through the helper.
3. Add network payload encoding/decoding and logs.
4. Integrate `PlayerChoiceSynchronizer` for affection choices.
5. Revisit existing relic-option host plans.
6. Harden Red Ascension combat state.
7. Add diagnostics and run beta/stable builds.

## Notes From HextechRunes

- Use sorted candidate pools before selecting.
- Encode final choices, not just RNG inputs.
- Prefer `PlayerChoiceSynchronizer` for gameplay choices.
- Add timeouts/fallbacks, but make fallback noisy in logs.
- Track combat proc state centrally when it affects repeated triggers.
