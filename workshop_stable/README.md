# Ancient Affection Stable Steam Workshop Prep

This mirrors the STS2 Mod Uploader UI workspace format used for PrismMod.

Primary uploader workspace:

`C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\.workshop\AncientAffection-Stable`

Manual local runtime copy:

`Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\AncientAffection`

Subscribed Workshop copy after upload/download:

`Y:\SteamLibrary\steamapps\workshop\content\2868840\3750930021`

Workshop item ID: `3750930021`. Stable and beta builds are uploaded as separate game-versioned updates under this same item.

This folder is for the normal STS2 branch. Build it with `-p:Sts2GameVersion=0.107.1`.

Upload rules:

- Upload with `public` visibility unless explicitly testing a separate private item.
- Use the same `mod_id.txt` as the beta/current workspace: `3750930021`.
- Never use the retired experimental stable item ID `3756790720`.
- After upload, assign the update to the normal STS2 branch in Steam's update-note game version controls.
- Keep dependencies listed in the STS2 mod manifest and mention them in the description.
- For local testing, use the manual `mods\AncientAffection` install.
- After upload, verify the subscribed Workshop copy only to confirm what Steam delivered.
- Public release is blocked until English and Simplified Chinese localization are checked against Spire Codex and obvious mismatches are removed.
