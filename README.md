# AncientAffection

AncientAffection adds profile-persistent affection interactions for Slay the Spire 2 ancient events.

## Install

Subscribe to Ancient Affection and its required dependencies on Steam Workshop. Steam keeps the installed Workshop copies updated.

- Ancient Affection Workshop item: `3750930021`
- BaseLib dependency: `3737335127`
- STS2-RitsuLib dependency: `3747602295`

## Legacy installer

The files under `installer` are retained only as historical artifacts from the pre-Workshop distribution method. They are not the current installation or release path.

The old installer was run with:

```bat
installer\딸깍 고대 호감도 모드 설치.cmd
```

It checks GitHub releases for AncientAffection, BaseLib, and RitsuLib and installs them into the manual mods folder. Do not use it to validate current Workshop releases.

Backups are written outside the game `mods` folder so Slay the Spire 2 will not detect backup files as mods.

For local development and branch switching, use the manual runtime mod folder:

`Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\AncientAffection`

The Steam subscribed Workshop copy is only for checking the result after an actual upload/download:

`Y:\SteamLibrary\steamapps\workshop\content\2868840\3750930021`

For branch-specific local testing, switch the manual runtime copy with:

```powershell
tools\switch_runtime.ps1 stable
tools\switch_runtime.ps1 beta
tools\switch_runtime.ps1 remove
tools\switch_runtime.ps1 status
```

The switcher writes to `Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\AncientAffection` by default and stores backups outside the game mod folder under `runtime_swaps\backups`. Use `-Target workshop` only when the Workshop item is still subscribed and the subscribed content folder is the intended runtime.

After feature work, prepare both game-version payloads with:

```powershell
tools\prepare_all_branches.ps1
```

Use `-SkipExport` for code-only changes, and `-InstallRuntime -RuntimeBranch stable|beta` to also copy one prepared branch into the local `mods` folder.

The beta payload requires beta API reference DLLs. If the installed game is on the stable branch, switch STS2 to beta first or pass `-BetaSts2ReferenceDir`.

The current Workshop release procedure is documented in `docs/WORKSHOP_RELEASE.md`.

Development builds reference BaseLib and the game-version-matched RitsuLib directly from their Steam Workshop subscription folders. This repository does not contain local copies of either dependency. The `refs` directory contains only STS2 and Harmony API snapshots for stable/beta compilation.

## Dependencies

- BaseLib 3.2.0 or newer
- STS2-RitsuLib 0.4.46 or newer

## Multiplayer Stability

Gameplay-affecting affection choices should be deterministic and synchronized.
Normal affection relic rewards use sorted canonical model IDs, stable player
keys, and a compact `PlayerChoiceResult` payload so remote peers can apply the
encoded result instead of rerolling locally.

See `docs/MULTIPLAYER_STABILITY_PLAN.md` for the active checklist.
