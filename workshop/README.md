# Ancient Affection Beta/Current Steam Workshop Payload

This mirrors the STS2 Mod Uploader UI workspace format used for PrismMod.

Primary uploader workspace:

`C:\Users\nagis\Documents\STS2-PrismMod\tools\sts2-mod-uploader-ui\.workshop\AncientAffection`

This folder holds the Public Beta/current payload for Workshop item `3750930021`. Stable and beta are separate game-versioned updates under the same item; this is not a separate beta item.

Manual local runtime copy:

`Y:\SteamLibrary\steamapps\common\Slay the Spire 2\mods\AncientAffection`

Subscribed Workshop copy after upload/download:

`Y:\SteamLibrary\steamapps\workshop\content\2868840\3750930021`

Upload rules:

- Upload with `public` visibility unless explicitly testing a separate private item.
- Keep `mod_id.txt` set to the existing Workshop item ID `3750930021`.
- Never create a separate stable or beta Workshop item.
- Keep dependencies listed in the STS2 mod manifest and mention them in the description.
- For local testing, use the manual `mods\AncientAffection` install.
- After upload, verify the subscribed Workshop copy only to confirm what Steam delivered.
- Public release is blocked until English and Simplified Chinese localization are checked against Spire Codex and obvious mismatches are removed.
