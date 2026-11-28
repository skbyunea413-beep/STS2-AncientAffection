# Current Handoff

Last updated: 2026-11-28

Use this note when opening a fresh session for the AncientAffection mod.
The durable build/upload rules remain in `MOD_WORKFLOW.md`; this file tracks the
latest STS2 API migration state. Do not upload from this handoff alone.

## Current Game And Dependency State

- Installed/current STS2 `public-beta` is `0.114.0` (commit `a7b9a9c0`, dated 2026-11-25).
- Current game references were copied to `refs/beta/0.114.0` (`sts2.dll` and `0Harmony.dll`).
- Stable reference DLLs remain in `refs/stable/0.107.1`.
- **`STS2-RitsuLib` dependency has been completely removed** from `src/AncientAffection.csproj`, `src/AncientAffection.json`, and all source files. Only `BaseLib` (`>= 3.2.0`, tested against `v3.4.8`) is required.
- Global `spire-codex` skill installed at `C:\Users\nagis\.gemini\config\skills\spire-codex\SKILL.md` for official 4-language terminology, Ancient pools, beta diffs, and update history queries.

## RitsuLib Removal & STS2 0.114.0 Migration Applied

- **Persistence (`AncientAffectionStore.cs`)**: Replaced `STS2RitsuLib.Data.ModDataStore` with a thread-safe profile-scoped JSON file store using `SaveManager` + `UserDataPathProvider`, preserving the exact existing path (`mod_data/AncientAffection/<profileDir>/ancient_affection.json`), `.tmp` atomic writes, `.backup` recovery, and `ProfileIdChanged` cache invalidation.
- **Pools & Powers**: Migrated `AncientAffectionAidCardPool` (`CustomCardPoolModel`), `AncientAffectionRelicPool` (`CustomRelicPoolModel`), `RedAscensionHardenedShellPower` (`CustomPowerModel`), and `RedAscensionReaperFormPower` (`CustomPowerModel`) to BaseLib abstracts with explicit `[CustomID(...)]` attributes so all existing `ModelId`s and localization keys remain unchanged.
- **Relic Icons & Ancient Options**: Replaced `ExternalAssetOverrideRegistry` with Harmony getters in `AncientAffectionRelicIconProvider`, replaced `ModAncientOptionRule` with `AncientAffectionOptionRule` + `AncientAffectionOptionInjector` (`GenerateInitialOptionsWrapper` postfix at `Priority.Normal`), and registered `MarriageRingRelic` / `NeowAidRelic` / `HellNeowAidRelic` via `ModHelper.AddModelToPool` in `MainFile.cs`.
- **STS2 `0.114.0` API Guards (`STS2_114_API`)**:
  - `CreatureCmd.LoseMaxHp`: `cardSource: null` on `0.114.0` vs `isFromCard: false` on older builds (`ImprovedDistinguishedCape`, `ImprovedLeafyPoultice`, `ImprovedSereTalon`).
  - `RelicModel.IsAllowedInternal`: used for `ImprovedSilverCrucible`, `ImprovedWingedBoots`, and `ImprovedMassiveScroll` on `0.114.0`.
  - `MerchantEntry.OnTryPurchaseUnsynchronized` + `MerchantCardRemovalEntry.SetPurchaseUncancelable`: used in `MerchantFavorPatch` on `0.114.0` (replacing removed `OnTryPurchaseWrapper`).
  - `CardPlay.Player` vs `CardPlay.Card.Owner`: guarded in `ImprovedVelvetChoker`.

## Ancient Relic Parity, Missing Relics & Localization Sync

- Synced diverged vanilla Ancient relics in `ImprovedAncientRelics.cs`:
  - `ImprovedDistinguishedCape`: switched from Max HP loss to random Curses (`1 / 1 / 0`) + 3 Apparitions.
  - `ImprovedSereTalon`: switched from Curses to Max HP loss (`6 / 3 / 0`) + Wishes (`3 / 4 / 5`).
  - `ImprovedSealOfGold`: updated gold cost to `2 / 1 / 0` (matching vanilla `3`).
  - `ImprovedToyBox`: increased Wax relics from `4` to `5` (`Combats = 4 / 5`) and added `if (IsUsedUp) return;` guard.
  - `ImprovedVelvetChoker`: switched to `CombatManager.Instance.History.CardPlaysStarted` counting.
  - `ImprovedJeweledMask`: updated from `SetToFreeThisTurn()` to `SetToFreeThisCombat()`.
- Added missing Neow relics (`#if STS2_BETA_API`): `ImprovedDowsingRod` (`DevotedDowsingRod` / `BelovedDowsingRod`) and `ImprovedNeowsSacrifice` (`DevotedNeowsSacrifice` / `BelovedNeowsSacrifice`), bringing `AncientAffectionRelicUpgrades` coverage to **102/102** Ancient-rarity relics on `0.114.0`.
- Added `FishingRod`, `Kaleidoscope`, `SilkenTress`, `DowsingRod`, and `NeowsSacrifice` to `NeowRelicFactories` and `AncientRelicFactories` in `AncientAffectionOptionFactory.cs`.
- Updated `eng`, `kor`, `zhs`, `jpn` `relics.json` using official Spire Codex API names and wording, and re-exported `dist/AncientAffection.pck`.

## Phase 1 Open Issue Fixes Applied

- `ShouldDisableNeowAffectionForCustomOptions` (`AncientAffectionRelicChoicePatch.cs`) now recognizes vanilla Neow `BLITZ` and active `RunState.Modifiers` options instead of stripping AncientAffection options on Blitz/Modifier runs.
- `TryCreateRetargetedOption` now logs structured warnings on failure paths instead of failing silently.
- `MerchantFavorPatch.RememberMerchantInventory` skips `inventory.IsBlitzShop` on `0.114.0`.

## Remaining Notes & Next Steps

- `AncientAffection.json` still declares `min_game_version: 0.105.0`; consider whether separate `min_game_version` / upload metadata checks are needed before any Steam release.
- The 173 `is not contained in any relic pool` warnings (previously from RitsuLib, if any remain from BaseLib/model scans) are expected when `AncientAffectionRelicPoolPatch` overrides `RelicModel.Pool`.
- Smoke-test `0.114.0` in-game using the newly installed `mods\AncientAffection` build:
  1. Boot without RitsuLib and verify existing `ancient_affection.json` profile data loads/saves cleanly.
  2. Test Neow normal, `Blitz`, and `Modifier` runs + `DowsingRod` / `NeowsSacrifice` / `DistinguishedCape` / `SereTalon` / `JeweledMask` / `ToyBox` / `SealOfGold` / `VelvetChoker`.
  3. Test Merchant favor minigame, ordinary shop discounts, and Blitz shop compatibility.
  4. Test multiplayer bond sync and AI Teammate runs if applicable.
- Upload only after user explicitly requests Steam upload.
