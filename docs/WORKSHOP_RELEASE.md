# Steam Workshop Release

## Current distribution

Ancient Affection is distributed through Steam Workshop. The legacy `installer`
directory is not part of the current release process.

- STS2 app ID: `2868840`
- Ancient Affection item ID: `3750930021`
- BaseLib dependency item: `3737335127`
- STS2-RitsuLib dependency item: `3747602295`
- Stable and beta payloads are game-versioned updates under the same Ancient
  Affection item.
- Retired experimental stable item `3756790720` must never be used.

## Source of truth

- Beta/current metadata and payload staging: `workshop`
- Stable metadata and payload staging: `workshop_stable`
- Beta/current uploader workspace:
  `C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\.workshop\AncientAffection`
- Stable uploader workspace:
  `C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\.workshop\AncientAffection-Stable`

Both release workspaces must contain `mod_id.txt` with `3750930021`. Historical
language or `initfix` workspaces are not release sources of truth.

## Release checklist

1. Finish manual smoke tests. Do not treat a successful compile as release
   approval.
2. Update `[BETA]` and `[STABLE]` change notes in both `workshop.json` files and
   all entries of both `workshop_localizations.json` files.
3. Check the branch prefixes:

   ```powershell
   & 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\check_workshop_branch_notes.ps1'
   ```

4. Export the shared PCK, build both game branches, and stage both payloads:

   ```powershell
   & 'C:\Users\nagis\Documents\STS2-AncientAffection\tools\prepare_all_branches.ps1'
   ```

5. Copy each staged payload and its matching metadata into the two uploader
   workspaces using the sync commands in `MOD_WORKFLOW.md`.
6. Verify each workspace contains the intended DLL, manifest, PCK, preview,
   metadata, and `mod_id.txt`. Confirm both manifests declare BaseLib and
   STS2-RitsuLib.
7. Upload beta/current from `AncientAffection` and stable from
   `AncientAffection-Stable`:

   ```powershell
   & 'C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\ModUploader-win-x64\ModUploader.exe' upload `
     -w 'C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\.workshop\AncientAffection'

   & 'C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\ModUploader-win-x64\ModUploader.exe' upload `
     -w 'C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\.workshop\AncientAffection-Stable'
   ```

8. In Steam's update-note controls, bind the `[BETA]` update to the Public Beta
   game version and the `[STABLE]` update to the normal game version. Identify
   them by prefix rather than list position.
9. Let Steam download the subscribed result, then verify
   `Y:\SteamLibrary\steamapps\workshop\content\2868840\3750930021` contains the
   expected DLL, manifest, and PCK.

## Localized Workshop metadata

The stock uploader updates only the default title and description. Existing
localized Steam title/description slots were historically updated with the
patched uploader at:

`C:\Users\nagis\Documents\STS2-ModUploader-LangPatch\publish\ModUploader.exe`

That uploader requires a workspace whose `workshop.json` contains the intended
`updateLanguage` plus the matching localized title and description. The old
language-specific workspaces show that this was done previously, but they may
contain stale payloads and change notes. Rebuild or refresh such a workspace
from the current branch staging folder before use; never upload an old language
workspace as-is.

The repository's `workshop_localizations.json` files are the localization map,
but the stock uploader does not automatically apply all entries. Localized
metadata publication therefore remains a separate explicit release step.

## Evidence from previous uploads

`mod-uploader.log` records a successful upload to item `3750930021`, including
the two existing dependency links. It proves the uploader and Steam account
worked previously, but it is not evidence that the current payload has been
uploaded or tested.
