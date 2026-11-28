# MOD_WORKFLOW

## Scope

Use this file for AncientAffection-specific paths, build/export/install/upload commands, and log locations. Prefer these commands over remembered paths.

## Current Handoff

For the latest active-session state, read `docs\CURRENT_HANDOFF.md` after this
workflow file. It records the most recent code changes and the first smoke tests
to run in a new session.

## Paths

- Repo: `C:\Users\nagis\Documents\STS2-AncientAffection`
- STS2 root: `Y:\SteamLibrary\steamapps\common\Slay the Spire 2`
- Manual runtime mod folder: `Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\AncientAffection`
- AI Teammate runtime folder: `Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\sts2AITeammate`
- AI Teammate wheel patch runtime folder: `Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\sts2AITeammateWheelPatch`
- AI Teammate local reference/docs shortcut target: `C:\Users\nagis\Documents\STS2-MOD-AIDIVE`
- AI Teammate patch/decompile workspace: `C:\Users\nagis\Documents\STS2DecompTemp\sts2AITeammatePatch`
- AI Teammate wheel patch source workspace: `C:\Users\nagis\Documents\STS2DecompTemp\sts2AITeammateWheelPatch`
- AI Teammate runtime backups: `C:\Users\nagis\Documents\STS2DecompTemp\sts2AITeammate_runtime_backups`
- Steam Workshop subscribed mod folder: `Y:\SteamLibrary\steamapps\workshop\content\2868840\3750930021`
- Workshop content folder: `C:\Users\nagis\Documents\STS2-AncientAffection\workshop\content`
- Stable Workshop content folder: `C:\Users\nagis\Documents\STS2-AncientAffection\workshop_stable\content`
- Runtime swap backups: `C:\Users\nagis\Documents\STS2-AncientAffection\runtime_swaps\backups`
- Workshop workspace: `C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\.workshop\AncientAffection`
- Stable Workshop workspace: `C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\.workshop\AncientAffection-Stable`
- Workshop item id: `3750930021`
- Stable and beta builds are uploaded as separate game-versioned updates under the same Workshop item ID. Do not use a separate stable Workshop item.
- Godot console: `C:\megadot\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe`
- STS2 runtime log: `C:\Users\nagis\AppData\Roaming\SlayTheSpire2\logs\godot.log`
- AncientAffection standalone Godot log: `C:\Users\nagis\AppData\Roaming\Godot\app_userdata\AncientAffection\logs\godot.log`
- Beta/current decompile (last extracted snapshot): `C:\Users\nagis\Documents\STS2-AncientAffection\tmp\sts2_0.111.0_decomp`
  (historical `0.111.0` snapshot; current `0.114.0` APIs are verified against `refs\beta\0.114.0\sts2.dll`)
- Beta 0.111.0 recovered PCK resources: `C:\Users\nagis\Documents\STS2BetaPck_0.111.0_Recovered_20260825`
- STALE, do not use for API checks: `C:\Users\nagis\Documents\STS2BetaDecompTemp` (2026-07-05, pre-`0.111`)
- STALE, do not use for API checks: `C:\Users\nagis\Documents\STS2DecompTemp` (2026-05-03, predates the `0.107.1` stable refs).
  Its non-decompile subfolders (AI Teammate workspaces, runtime backups) are still current and referenced above.
- Stable build reference DLLs: `C:\Users\nagis\Documents\STS2-AncientAffection\refs\stable\0.107.1`
- Beta build reference DLLs: `C:\Users\nagis\Documents\STS2-AncientAffection\refs\beta\0.114.0`
- MPGA shortcuts: `Y:\AI_MPGA\STS2DecompTemp - 바로 가기.lnk`, `Y:\AI_MPGA\STS2BetaDecompTemp - 바로 가기.lnk`

## Build

```powershell
dotnet build 'C:\Users\nagis\Documents\STS2-AncientAffection\src\AncientAffection.csproj' -c Release
```

By default, build only creates `src\.godot\mono\temp\bin\Release\AncientAffection.dll`. It does not update the PCK and does not copy files into the game `mods` folder. For local runtime testing, install or switch into the manual `mods\AncientAffection` folder.

BaseLib is referenced directly from its subscribed Workshop folder (`3737335127`). `STS2-RitsuLib` is no longer a dependency of `AncientAffection`. The repository does not keep a local BaseLib copy, and the build must fail if the subscribed BaseLib dependency is unavailable.

The project-local `refs` folders contain only branch-specific `sts2.dll` and `0Harmony.dll` API snapshots. They are not BaseLib caches. These game API references should come from `refs`, not from the mutable installed game folder or decompile cache. Override discovery only when testing an intentional alternate Steam library or game branch:

```powershell
dotnet build 'C:\Users\nagis\Documents\STS2-AncientAffection\src\AncientAffection.csproj' -c Release -p:Sts2GameVersion=0.107.1
dotnet build 'C:\Users\nagis\Documents\STS2-AncientAffection\src\AncientAffection.csproj' -c Release -p:WorkshopContentRoot='Y:\SteamLibrary\steamapps\workshop\content\2868840'
```

Build targets:

- Beta/current item: build against the installed game version, currently `0.114.0` on `public-beta`.
- Stable build: build with `-p:Sts2GameVersion=0.107.1`. Keep BaseLib dependency; only the STS2 branch target and compile-time constants (`STS2_BETA_API`, `STS2_109_API`, `STS2_114_API`) change.
- Dependency source: always use the current Steam Workshop subscription (`3737335127` for BaseLib). Do not copy BaseLib into this repository.
- Default working policy: every gameplay/content change should be kept compatible with both stable and beta APIs, then prepared for both payload folders before release or broad testing.

Build reference refresh:

```powershell
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\copy_sts2_refs.ps1' stable -Version 0.107.1
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\copy_sts2_refs.ps1' beta -Version 0.114.0
```

Run the stable command while the installed game is on the normal branch. Run the beta command after switching the installed game to the beta branch. Do not overwrite the stable refs with beta DLLs or beta refs with stable DLLs.

## Two-Version Policy

Design and implement new features for both STS2 branches from the start. Do not assume that code which works on stable will work on beta, or that beta-only API signatures exist on stable. Before changing vanilla hooks, card play behavior, damage/block hooks, relic acquisition, multiplayer synchronization, event options, or UI nodes, compare the relevant implementation in both decompile/API caches:

- Beta/current decompile and API cache: `C:\Users\nagis\Documents\STS2-AncientAffection\tmp\sts2_0.111.0_decomp`
- Stable/normal decompile and API cache: none is current. `STS2DecompTemp` is from
  2026-05-03 and predates `0.107.1`, so do not treat it as the stable API. Decompile
  `refs\stable\0.107.1\sts2.dll` into a fresh versioned folder before relying on
  stable-side implementation details.

These decompile caches are for reading implementation details. Compilation should use the project-local reference DLL folders:

- Stable/normal compile refs: `C:\Users\nagis\Documents\STS2-AncientAffection\refs\stable\0.107.1`
- Beta/current compile refs: `C:\Users\nagis\Documents\STS2-AncientAffection\refs\beta\0.114.0`

When the two branches differ, use compile-time branch guards or branch-specific helper methods instead of reusing one branch's signature blindly. After the change, prepare both payloads with `tools\prepare_all_branches.ps1`; a single-branch build is only acceptable for narrow investigation or an explicitly stable-only/beta-only hotfix.

When checking vanilla implementation details, use the decompile cache that matches the target branch:

- Beta/current behavior and API checks: `tmp\sts2_0.111.0_decomp`
- Beta/current scenes, assets, and localization checks: use the versioned
  recovered PCK path above. Do not use the stale July 5
  `STS2BetaDecompTemp\PCK_Recovered` folder for 0.111.0 resource checks.
- Stable/normal behavior and API checks: decompile `refs\stable\0.107.1\sts2.dll`
  first. `STS2DecompTemp` is a 2026-05-03 snapshot and reports pre-`0.111` behavior
  (for example the old card-selection `BeautifulBracelet`), so it will silently give
  wrong answers.

Always confirm a decompile cache still matches its branch before trusting it:

```powershell
Get-FileHash 'C:\Users\nagis\Documents\STS2-AncientAffection\refs\beta\0.111.0\sts2.dll'
Get-FileHash 'Y:\SteamLibrary\steamapps\common\Slay the Spire 2\data_sts2_windows_x86_64\sts2.dll'
```

If those hashes differ, the installed game moved ahead of `refs`; refresh the refs with
`tools\copy_sts2_refs.ps1` and re-decompile into a new `tmp\sts2_<version>_decomp`
folder before auditing Harmony targets.

This MSBuild copy mode only copies the DLL and manifest, not the PCK. Prefer the runtime switch scripts below when testing gameplay changes that include resources or localization:

```powershell
dotnet build 'C:\Users\nagis\Documents\STS2-AncientAffection\src\AncientAffection.csproj' -c Release -p:CopyToManualModsOnBuild=true
```

## Spire Codex API

Use Spire Codex API when changing localization, vanilla behavior descriptions, or STS2-style text. Treat Codex data as a reference for vanilla names, wording, event/relic/card mechanics, and dialogue tone before inventing phrasing.

Base references:

- API root: `https://spire-codex.com/api`
- API docs: `https://spire-codex.com/docs`
- OpenAPI JSON: `https://spire-codex.com/openapi.json`

Common checks:

```powershell
Invoke-RestMethod 'https://spire-codex.com/api/search?q=Neow&lang=kor'
Invoke-RestMethod 'https://spire-codex.com/api/events?type=Ancient&lang=jpn'
Invoke-RestMethod 'https://spire-codex.com/api/relics?ancient=neow&lang=zhs'
Invoke-RestMethod 'https://spire-codex.com/api/cards?search=Apotheosis&lang=eng'
```

Localization usage:

- Compare card, relic, power, keyword, event, and ancient names against Codex before editing `src\AncientAffection\localization\*\*.json`.
- Check each supported language separately: `eng`, `kor`, `zhs`, and `jpn`.
- Preserve STS2 markup style such as `[gold]`, `[blue]`, `[red]`, `[sine]`, `[jitter]`, `NL`, and dynamic placeholders.

Behavior usage:

- For vanilla-inspired relic/card/event effects, check Codex entries first so descriptions match actual STS2 behavior.
- For ancient relic rewards, use filters such as `/api/relics?ancient=neow&lang=eng` to verify original relic pools and naming.
- For event and ancient dialogue behavior, use `/api/events?type=Ancient&lang=<lang>` and specific `/api/events/{event_id}?lang=<lang>` lookups where possible.

Text style usage:

- Use Codex event and ancient dialogue as the style baseline for sentence length, speaker tone, button wording, and BBCode-like color emphasis.
- For Japanese localization, also check project references in `workshop\jpn_codex_name_reference.json` and `workshop\jpn_ancient_dialogue_style_reference.json`.
- After localization or Godot resource changes, export the PCK; a normal `dotnet build` does not update localized resources in `AncientAffection.pck`.

## UI & Dialogue Text Rules (Permanent)

Follow these layout constraints for all Ancient event UI and dialogue text across `kor`, `eng`, `jpn`, and `zhs`:

- **Option button titles and descriptions (1-line max)**: Write only essential information that fits cleanly on **one single line** at 1080p/16:9 (matching vanilla relic options). Never let option buttons wrap onto 2 lines or include `NL` line breaks.
  - Visual length budgets (excluding BBCode tags): `kor` <= 28 chars, `eng` <= 48 chars, `jpn` <= 26 chars, `zhs` <= 22 chars.
- **Speech bubble dialogue lines (native sequential bubbles)**: Never cram multi-sentence or long text into a single speech bubble where it wraps awkwardly. Instead, split longer dialogue into sequential native `AncientDialogueLine` beats using continuation keys (`<baseKey>`, `<baseKey>.1`, `<baseKey>.2`, ...), which advance natively on click via `AncientDialogueTier.CollectSequentialKeys`.
  - Visual length budgets per bubble (excluding BBCode tags): `kor` <= 32 chars, `eng` <= 58 chars, `jpn` <= 28 chars, `zhs` <= 24 chars.
  - Keep 100% key parity across `kor`, `eng`, `jpn`, and `zhs` (identical continuation key suffixes for every split dialogue).

## Export PCK

Run after localization, images, Godot resources, or manifest resources change.

```powershell
& 'C:\megadot\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe' `
  --headless `
  --path 'C:\Users\nagis\Documents\STS2-AncientAffection\src' `
  --export-pack BasicExport 'C:\Users\nagis\Documents\STS2-AncientAffection\dist\AncientAffection.pck'
```

## Install Locally

Use this for manual local testing from the game `mods` folder. If the Workshop item is unsubscribed, the copied Workshop content folder is not a reliable runtime target; install to this manual folder instead.

If the Workshop item is also subscribed, avoid enabling a second Workshop copy while testing. The local reference copy for development is the manual `mods\AncientAffection` folder.

```powershell
$repo = 'C:\Users\nagis\Documents\STS2-AncientAffection'
$runtime = 'Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\AncientAffection'
New-Item -ItemType Directory -Force -Path $runtime | Out-Null
Copy-Item -LiteralPath "$repo\src\.godot\mono\temp\bin\Release\AncientAffection.dll" -Destination "$runtime\AncientAffection.dll" -Force
Copy-Item -LiteralPath "$repo\src\AncientAffection.json" -Destination "$runtime\AncientAffection.json" -Force
Copy-Item -LiteralPath "$repo\dist\AncientAffection.pck" -Destination "$runtime\AncientAffection.pck" -Force
```

## Prepare Workshop Content

This prepares the upload payload. It does not update the runtime mod folder by itself. Use `tools\switch_runtime.ps1` or `tools\prepare_current.ps1 -InstallRuntime` to copy a prepared payload into the manual `mods\AncientAffection` runtime folder.

```powershell
$repo = 'C:\Users\nagis\Documents\STS2-AncientAffection'
$content = "$repo\workshop\content"
New-Item -ItemType Directory -Force -Path $content | Out-Null
Copy-Item -LiteralPath "$repo\src\.godot\mono\temp\bin\Release\AncientAffection.dll" -Destination "$content\AncientAffection.dll" -Force
Copy-Item -LiteralPath "$repo\src\AncientAffection.json" -Destination "$content\AncientAffection.json" -Force
Copy-Item -LiteralPath "$repo\dist\AncientAffection.pck" -Destination "$content\AncientAffection.pck" -Force
```

## Prepare Both Branches

Use this after adding features or changing shared behavior. It exports the shared PCK once, builds the beta/current DLL for `0.114.0`, builds the stable DLL for `0.107.1`, and copies each branch's payload into its matching content folder.

```powershell
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\prepare_all_branches.ps1'
```

Fast code-only check when resources/localization did not change:

```powershell
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\prepare_all_branches.ps1' -SkipExport
```

Build both payloads and install one branch into the local runtime `mods\AncientAffection` folder:

```powershell
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\prepare_all_branches.ps1' -InstallRuntime -RuntimeBranch stable
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\prepare_all_branches.ps1' -InstallRuntime -RuntimeBranch beta
```

If STS2 beta moves to a new API version, override it explicitly:

```powershell
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\prepare_all_branches.ps1' -BetaGameVersion 0.114.0
```

The beta build must compile against beta API reference DLLs. If `refs\beta\0.114.0` is missing, switch the installed game to beta and run `tools\copy_sts2_refs.ps1 beta -Version 0.114.0`, or pass an explicit beta reference folder after preparing one:

```powershell
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\prepare_all_branches.ps1' `
  -BetaSts2ReferenceDir 'C:\path\to\beta\refs'
```

The script treats build/export failures as fatal. Do not use a stable DLL as a beta payload or a beta DLL as a stable payload.

## Prepare Stable Workshop Content

This prepares the normal STS2 branch payload. It intentionally builds against `0.107.1`; upload it to the same Workshop item ID and assign the matching game version in Steam's update-note version controls.

```powershell
$repo = 'C:\Users\nagis\Documents\STS2-AncientAffection'
$content = "$repo\workshop_stable\content"

dotnet build "$repo\src\AncientAffection.csproj" -c Release -p:Sts2GameVersion=0.107.1

New-Item -ItemType Directory -Force -Path $content | Out-Null
Copy-Item -LiteralPath "$repo\src\.godot\mono\temp\bin\Release\AncientAffection.dll" -Destination "$content\AncientAffection.dll" -Force
Copy-Item -LiteralPath "$repo\src\AncientAffection.json" -Destination "$content\AncientAffection.json" -Force
Copy-Item -LiteralPath "$repo\dist\AncientAffection.pck" -Destination "$content\AncientAffection.pck" -Force
```

## Sync Uploader Workspace

Run this after `Prepare Workshop Content` and before uploading. The uploader reads from the PrismMod uploader workspace, not directly from `workshop\content`.

```powershell
$repo = 'C:\Users\nagis\Documents\STS2-AncientAffection'
$ws = 'C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\.workshop\AncientAffection'
New-Item -ItemType Directory -Force -Path $ws, "$ws\content" | Out-Null
Copy-Item -LiteralPath "$repo\workshop\workshop.json" -Destination "$ws\workshop.json" -Force
Copy-Item -LiteralPath "$repo\workshop\workshop_localizations.json" -Destination "$ws\workshop_localizations.json" -Force
Copy-Item -LiteralPath "$repo\workshop\workshop_description_en.md" -Destination "$ws\workshop_description_en.md" -Force
Copy-Item -LiteralPath "$repo\workshop\workshop_description_ko.md" -Destination "$ws\workshop_description_ko.md" -Force
Copy-Item -LiteralPath "$repo\workshop\workshop_description_zhs.md" -Destination "$ws\workshop_description_zhs.md" -Force
Copy-Item -LiteralPath "$repo\workshop\workshop_description_jpn.md" -Destination "$ws\workshop_description_jpn.md" -Force
Copy-Item -LiteralPath "$repo\workshop\content\AncientAffection.dll" -Destination "$ws\content\AncientAffection.dll" -Force
Copy-Item -LiteralPath "$repo\workshop\content\AncientAffection.json" -Destination "$ws\content\AncientAffection.json" -Force
Copy-Item -LiteralPath "$repo\workshop\content\AncientAffection.pck" -Destination "$ws\content\AncientAffection.pck" -Force
Copy-Item -LiteralPath "$repo\workshop\content\AncientAffection.dll" -Destination "$ws\AncientAffection.dll" -Force
Copy-Item -LiteralPath "$repo\workshop\content\AncientAffection.json" -Destination "$ws\AncientAffection.json" -Force
Copy-Item -LiteralPath "$repo\workshop\content\AncientAffection.pck" -Destination "$ws\AncientAffection.pck" -Force
```

## Sync Stable Uploader Workspace

Run this after `Prepare Stable Workshop Content`. The stable uploader workspace must use the same `mod_id.txt` value as the beta/current workspace: `3750930021`.

```powershell
$repo = 'C:\Users\nagis\Documents\STS2-AncientAffection'
$ws = 'C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\.workshop\AncientAffection-Stable'
New-Item -ItemType Directory -Force -Path $ws, "$ws\content" | Out-Null
Copy-Item -LiteralPath "$repo\workshop_stable\workshop.json" -Destination "$ws\workshop.json" -Force
Copy-Item -LiteralPath "$repo\workshop_stable\workshop_localizations.json" -Destination "$ws\workshop_localizations.json" -Force
Copy-Item -LiteralPath "$repo\workshop_stable\workshop_description_en.md" -Destination "$ws\workshop_description_en.md" -Force
Copy-Item -LiteralPath "$repo\workshop_stable\workshop_description_ko.md" -Destination "$ws\workshop_description_ko.md" -Force
Copy-Item -LiteralPath "$repo\workshop_stable\workshop_description_zhs.md" -Destination "$ws\workshop_description_zhs.md" -Force
Copy-Item -LiteralPath "$repo\workshop_stable\workshop_description_jpn.md" -Destination "$ws\workshop_description_jpn.md" -Force
Copy-Item -LiteralPath "$repo\workshop_stable\content\AncientAffection.dll" -Destination "$ws\content\AncientAffection.dll" -Force
Copy-Item -LiteralPath "$repo\workshop_stable\content\AncientAffection.json" -Destination "$ws\content\AncientAffection.json" -Force
Copy-Item -LiteralPath "$repo\workshop_stable\content\AncientAffection.pck" -Destination "$ws\content\AncientAffection.pck" -Force
Copy-Item -LiteralPath "$repo\workshop_stable\content\AncientAffection.dll" -Destination "$ws\AncientAffection.dll" -Force
Copy-Item -LiteralPath "$repo\workshop_stable\content\AncientAffection.json" -Destination "$ws\AncientAffection.json" -Force
Copy-Item -LiteralPath "$repo\workshop_stable\content\AncientAffection.pck" -Destination "$ws\AncientAffection.pck" -Force
```

## Full Build/Export/Prepare

For new work, prefer `Prepare Both Branches`. This single-branch flow is kept for quick beta/current payload refreshes.

```powershell
$repo = 'C:\Users\nagis\Documents\STS2-AncientAffection'
$godot = 'C:\megadot\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64_console.exe'
$content = "$repo\workshop\content"

dotnet build "$repo\src\AncientAffection.csproj" -c Release
& $godot --headless --path "$repo\src" --export-pack BasicExport "$repo\dist\AncientAffection.pck"

New-Item -ItemType Directory -Force -Path $content | Out-Null
Copy-Item -LiteralPath "$repo\src\.godot\mono\temp\bin\Release\AncientAffection.dll" -Destination "$content\AncientAffection.dll" -Force
Copy-Item -LiteralPath "$repo\src\AncientAffection.json" -Destination "$content\AncientAffection.json" -Force
Copy-Item -LiteralPath "$repo\dist\AncientAffection.pck" -Destination "$content\AncientAffection.pck" -Force
```

## Workshop Subscription Parity

Use this only after an actual Steam upload/download when checking what subscribers receive. Normal local testing uses the manual runtime folder.

```powershell
$subscribed = 'Y:\SteamLibrary\steamapps\workshop\content\2868840\3750930021'
$manual = 'Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\AncientAffection'
Test-Path -LiteralPath $manual
Get-ChildItem -LiteralPath $subscribed | Select-Object Name,Length,LastWriteTime
Get-Content -Raw "$subscribed\AncientAffection.json"
```

Expected uploaded Workshop state:

- `$subscribed` should contain `AncientAffection.dll`, `AncientAffection.json`, and `AncientAffection.pck`.
- `$subscribed\AncientAffection.json` should include the Workshop dependency: `BaseLib`.

For day-to-day testing, do not manually copy development files into the subscribed Workshop folder. Steam may overwrite that folder, and if the item is unsubscribed the folder is not a reliable runtime target.

## Workshop Runtime Swap

For local runtime testing, prepared stable and beta payloads are swapped into the manual `mods\AncientAffection` folder. The script can still target the subscribed Workshop folder with `-Target workshop` for rare upload-parity checks, but development should use the manual target.

When the user asks to switch AncientAffection between stable/beta for local testing, also consider AI Teammate branch compatibility without asking again. If a beta-specific AI Teammate payload or patch is available, switch AI Teammate and `sts2AITeammateWheelPatch` to the matching beta payload at the same time. If no separate AI Teammate beta payload exists, leave the current AI Teammate runtime files in place and report that there is no distinct beta payload to install.

Current AI Teammate beta check:

- STS2 public beta uses a changed combat turn transition path around `CombatManager.StartTurn`, `SetReadyToEndTurn`, and `SetReadyToBeginEnemyTurn`.
- The runtime log can show repeated `[AITeammate] ReadyToBeginEnemyTurn` and `[AITeammate] ReadyToEndTurn` messages when AI Teammate is active on beta.
- The wheel patch currently guards suspicious start-turn auto-ready calls, suppresses premature `SetReadyToBeginEnemyTurn` for alive AI players that are not actually ready to end turn, and briefly delays AI ticks until energy sync. The delay must stay short; long waits before choosing actions are usually caused by this guard, not by AncientAffection.
- As of 2026-07-06, `sts2AITeammateWheelPatch` uses a short turn-start delay of 150-350 ms and an energy-sync wait of 1.5 seconds. Do not restore the old 2.6-3.6 second / 9 second wait unless debugging a hard sync failure.
- As of 2026-07-06, `sts2AITeammateWheelPatch` fast-selects AncientAffection Neow event options such as `ANCIENT_AFFECTION_MULTIPLAYER_BOND` before AI Teammate runs its expensive event/deck planner. Keep this path in place so AI teammates do not spend several seconds evaluating starter decks before choosing the fourth affection option. The fast-select path may suppress duplicate log lines, but it must keep returning the same event action until AI Teammate commits it; returning an empty action list before commit causes `could not resolve actionId ... at commit time` and stalls the initial Neow event.
- The fast AncientAffection event path must not call AI Teammate's deterministic card selector scope on beta. If the log shows `CardSelectCmd.PushSelector(MegaCrit.Sts2.Core.TestSupport.ICardSelector)` missing from `CreateDeterministicCardSelectorScope`, the event action is found but fails before voting, so AI players repeatedly choose the same Neow option without committing it.
- In AI Teammate loopback runs, AncientAffection must not wait for remote `PlayerChoiceSynchronizer` payloads from AI-controlled non-local players. The host is driving those players locally, so `MultiplayerBond` should log `aiLoopback=True`, skip remote payload/ack waits, and immediately apply the deterministic reward after `reserved choice`.
- The current local `sts2AITeammate.dll` may contain an older embedded copy of `Sts2AiTeammateWheelPatch.MainFile`. Disable that embedded `ModInitializerAttribute` with `C:\Users\nagis\Documents\STS2DecompTemp\sts2AITeammatePatch` and let the separate `mods\sts2AITeammateWheelPatch` DLL provide the active wheel patch. On startup, the log should not show `Sts2AiTeammateWheelPatch.MainFile` being initialized from `sts2AITeammate.dll`.
- If AI Teammate goes into repeated turn advancement on beta, inspect `C:\Users\nagis\AppData\Roaming\SlayTheSpire2\logs\godot.log` for `[AITeammate]`, `[AITeammateWheel]`, `SetReadyToEndTurn`, and `ReadyToBeginEnemyTurn` before blaming AncientAffection.
- If beta testing shows heavy input/combat lag or combat freeze with animation-heavy Workshop mods such as `AncientWaifus` or `Booba-Necrobinder-Mod`, inspect the log for `MissingMethodException` on `MegaAnimationState.SetAnimation(System.String, Boolean, Int32)` or `MegaAnimationState.AddEmptyAnimation(Int32)`. Beta `0.108.0` changed these calls to return `void`; patch the Workshop DLL with `Y:\AI_MPGA\AncientWaifusBetaPatch` or disable that mod before profiling AncientAffection or AI Teammate. Keep original DLL backups outside the game/workshop mod folders, for example under `C:\Users\nagis\Documents\STS2DecompTemp\sts2AITeammate_runtime_backups`.

Switching runtime files does not replace branch-specific builds. Rebuild the payload for the target branch before swapping when code has changed:

- Stable/normal runtime: build with `-p:Sts2GameVersion=0.107.1` so the DLL uses the stable STS2 API.
- Beta/current runtime: build against the installed beta/current game version (`0.114.0`).
- Do not reuse a beta DLL on stable or a stable DLL on beta; STS2 API signatures such as card damage hooks can differ between branches.

Keep backups outside the game mod folder. Use:

```powershell
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\switch_runtime.ps1' status
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\switch_runtime.ps1' stable
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\switch_runtime.ps1' beta
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\switch_runtime.ps1' remove
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\switch_runtime.ps1' stable -Target workshop
```

Behavior:

- `stable` copies `workshop_stable\content\AncientAffection.dll/json/pck` into the selected runtime target.
- `beta` copies `workshop\content\AncientAffection.dll/json/pck` into the selected runtime target.
- `remove` backs up and removes the three AncientAffection runtime files from the selected runtime target.
- The default target is manual: `Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\AncientAffection`.
- `-Target workshop` uses `Y:\SteamLibrary\steamapps\workshop\content\2868840\3750930021`.
- Before each swap, the previous runtime files are copied to `runtime_swaps\backups\<timestamp>-<target>-before-<mode>`.
- Do not place backup folders inside `Y:\SteamLibrary\steamapps\workshop\content\2868840\3750930021` or the game `mods` folder.
- Close STS2 before swapping. Steam may later overwrite the subscribed folder during Workshop updates.
- If AA relics show as `deprecated_relic`, `구식 유물`, or `NOPE`, check that the mod DLL is actually loaded from either the subscribed item or the manual `mods\AncientAffection` folder. A stale Workshop content folder after unsubscribing is a common cause of `Unknown ModelId` relic warnings.

## Upload

Only upload when explicitly requested.

The current release checklist is also summarized in `docs\WORKSHOP_RELEASE.md`. The installer directory is legacy and is not part of Workshop release preparation.

Before uploading the beta/current item, run `Full Build/Export/Prepare`, then `Sync Uploader Workspace`. After uploading, let Steam update the subscribed Workshop folder and verify `Y:\SteamLibrary\steamapps\workshop\content\2868840\3750930021` with the `Workshop Subscription Parity` check.

When uploading after a feature change, first run `Prepare Both Branches`, then sync the beta/current uploader workspace and the stable uploader workspace from their matching payload folders. Upload both builds to Workshop item `3750930021` and bind each update to the correct game version in Steam's update-note controls.

Do not use the retired experimental stable item ID `3756790720`. Historical uploader workspaces whose names contain `initfix` may still point at that item and must not be used. The only release workspaces are `AncientAffection` and `AncientAffection-Stable`, and both must contain `mod_id.txt` with `3750930021`.

Workshop change notes must identify the target branch in the first token:

- Beta/current upload notes start with `[BETA]`.
- Stable/normal upload notes start with `[STABLE]`.
- Before upload, verify `workshop\workshop.json` uses `[BETA]` and `workshop_stable\workshop.json` uses `[STABLE]`.
- Upload order can make Steam show two same-time entries. Use the prefix, not position alone, when binding update notes to game versions.

Run this check before syncing/uploader upload:

```powershell
& 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\check_workshop_branch_notes.ps1'
```

For a stable-only hotfix, run `Prepare Stable Workshop Content`, then `Sync Stable Uploader Workspace`. Upload it to Workshop item `3750930021`, then use Steam's update-note game version setting to bind that update to the normal STS2 branch. Do not create or use a separate stable Workshop item.

Steam Workshop metadata is localized separately. Before uploading, check both the repo `workshop` folder and the uploader workspace:

- Base metadata: `workshop.json`
- Localization map: `workshop_localizations.json`
- English description: `workshop_description_en.md`
- Korean description: `workshop_description_ko.md`
- Simplified Chinese description: `workshop_description_zhs.md`
- Japanese description: `workshop_description_jpn.md`

`workshop_localizations.json` maps each Steam language to its own title, description file, and change note. Do not rely on `workshop.json` alone when preparing a release.

The stock STS2 `ModUploader.exe` only uploads the default `workshop.json` title/description. Steam Workshop localized title/description slots require `ISteamUGC::SetItemUpdateLanguage` before `SetItemTitle`/`SetItemDescription`. For localized metadata updates, use the local patched uploader copy:

```powershell
& 'C:\Users\nagis\Documents\STS2-ModUploader-LangPatch\publish\ModUploader.exe' upload `
  -w 'C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\.workshop\AncientAffection-koreana-update'
```

The localized workspace `workshop.json` must include `updateLanguage`, for example `"koreana"`, and the matching localized title/description.

```powershell
& 'C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\ModUploader-win-x64\ModUploader.exe' upload `
  -w 'C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\.workshop\AncientAffection'
```

## Logs

For live STS2 runtime failures, read this first:

```powershell
Get-Content 'C:\Users\nagis\AppData\Roaming\SlayTheSpire2\logs\godot.log' -Tail 300
```

For standalone Godot/export project behavior:

```powershell
Get-Content 'C:\Users\nagis\AppData\Roaming\Godot\app_userdata\AncientAffection\logs\godot.log' -Tail 300
```
