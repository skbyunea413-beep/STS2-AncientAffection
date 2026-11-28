# AncientAffection

AncientAffection adds profile-persistent affection interactions, multi-branch Ancient story conversations, and the Vakuu Boss Fight for Slay the Spire 2.

## Highlights

- **Per-Character Affection & Ancient Story Conversations**: Dedicated affection progression and multi-branch Ironclad story arcs across **Neow**, **The Architect**, and **Vakuu** (including the Resistance gauge, Mercy vs. permanent Obliteration branches, marriage/red affection choices, and persistent profile progress).
- **Vakuu Boss Fight (`VAKUU_BOSS_FIGHT`)**: Full Spine 4.2.43 boss animations, custom VFX and voice/SFX audio, the **"First Demon" pre-combat duel event**, and seamless post-victory story resume.
- **4-Language Readability Overhaul (`kor` / `eng` / `zhs` / `jpn`)**: Crisp single-line option titles and descriptions paired with native sequential multi-bubble dialogues across all four supported languages.
- **Dual-Branch Support**: Shipped for both **Slay the Spire 2 Public Beta (`0.114.0`)** and **Normal/Stable (`0.107.1`)**.

## Dependencies

- **BaseLib 3.2.0 or newer** (Steam Workshop ID: `3737335127`)
  - *`STS2-RitsuLib` is no longer required.*

## Install

### Option 1: Steam Workshop (Recommended)

Subscribe to **Ancient Affection** and **BaseLib** on Steam Workshop. Steam keeps the Workshop copies updated automatically:

- Ancient Affection Workshop item: `3750930021`
- BaseLib dependency: `3737335127`

### Option 2: Manual Install via GitHub Releases

Download the release archive matching your Slay the Spire 2 game branch from the [GitHub Releases](https://github.com/skbyunea413-beep/STS2-AncientAffection/releases) page:

- **Public Beta (`0.114.0`)**: `AncientAffection-Beta-0.114.0.zip`
- **Normal / Stable (`0.107.1`)**: `AncientAffection-Stable-0.107.1.zip`

Extract the `AncientAffection/` folder (containing `AncientAffection.dll`, `AncientAffection.json`, and `AncientAffection.pck`) directly into your game's `mods/` directory:

```text
<Slay the Spire 2>/mods/AncientAffection/
  ├── AncientAffection.dll
  ├── AncientAffection.json
  └── AncientAffection.pck
```

Ensure **BaseLib 3.2.0+** is also installed (via Steam Workshop or `<Slay the Spire 2>/mods/BaseLib/`).

## Local Development & Branch Switching

For local development and branch switching, use the manual runtime mod folder:

`Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\AncientAffection`

The Steam subscribed Workshop copy is only for checking the result after an actual upload/download:

`Y:\SteamLibrary\steamapps\workshop\content\2868840\3750930021`

Switch the local manual runtime copy with:

```powershell
tools\switch_runtime.ps1 stable
tools\switch_runtime.ps1 beta
tools\switch_runtime.ps1 remove
tools\switch_runtime.ps1 status
```

The switcher writes to `Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\AncientAffection` by default and stores backups outside the game mod folder under `runtime_swaps\backups`. Use `-Target workshop` only when the Workshop item is still subscribed and the subscribed content folder is the intended runtime.

Prepare both game-version payloads with:

```powershell
tools\prepare_all_branches.ps1
```

Use `-SkipExport` for code-only changes, and `-InstallRuntime -RuntimeBranch stable|beta` to also copy one prepared branch into the local `mods` folder.

The beta payload requires beta API reference DLLs. If the installed game is on the stable branch, switch STS2 to beta first or pass `-BetaSts2ReferenceDir`.

Development builds reference BaseLib directly from its Steam Workshop subscription folder. The `refs` directory (gitignored) holds local STS2 and Harmony API snapshots for stable/beta compilation. See `docs/WORKSHOP_RELEASE.md` for the Workshop release procedure.

## Multiplayer Stability

Gameplay-affecting affection choices are deterministic and synchronized. Normal affection relic rewards use sorted canonical model IDs, stable player keys, and a compact `PlayerChoiceResult` payload so remote peers apply the encoded result instead of rerolling locally.

See `docs/MULTIPLAYER_STABILITY_PLAN.md` for the active checklist.
