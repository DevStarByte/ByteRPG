# Assets

Art and audio go here, grouped by kind: `characters/`, `hats/`, `pets/`, `props/`, `textures/`, `audio/`.
Use `.glb` for models (export from Blender with "Apply Modifiers"), `.png` for textures, `.ogg` for sound.
Characters are still placeholder shapes built in code; the model loading rules will be documented here once that pipeline exists.

## Audio

Every sound and song is synthesized in code (`scripts/core/Audio.cs`), so nothing here is required. To replace one, drop an `.ogg` with the same name in:

- `audio/sfx/<name>.ogg`: `click`, `blip`, `chat`, `swing`, `zap`, `bow`, `throw`, `heal`, `sparkle`, `hit`, `pop`, `hurt`, `down`, `revive`, `levelup`, `fanfare`, `pickup`, `craft`, `eat`, `splash`, `bite`, `catch`, `gather`, `portal`, `slam`, `emote`, `whistle`, `wedding`, `ending`, `sleep`, `morning`, `buy`, `drop`, `coins`, `gift`, `donate`
- `audio/music/<song>.ogg` (loops): `menu`, `town`, `home`, `meadow`, `forest`, `cave`, `arena`, `farm`

A level plays the song named in its `Music` field in the Inspector, or else the one named after its file (`Town.tscn` plays `town`; Cozy Lane plays `home`, Snowball Field plays `arena`). Players set music and sound volume in Settings.
