# Assets

Art and audio go here, grouped by kind: `characters/`, `hats/`, `pets/`, `props/`, `textures/`, `audio/`.
Use `.glb` for models (export from Blender with "Apply Modifiers"), `.png` for textures, `.ogg` for sound.

## Props

A town prop (mailbox, sell crate, shop stall, ...) uses `props/<ClassName>.glb` instead of its code-built look when that file exists. Only the look changes: the collider, sign label, particles and what the prop does stay in code (`scripts/world/<ClassName>.cs`), so keep a new model about the same size.

- Edit one: open the `.glb` in Blender, change it, export it back over the same file.
- Colors: each material's base color is used, drawn in the toon style. A material named `noline` gets no outline (for small details).
- Go back to the code look: delete the `.glb`.
- Export code looks again: `godot-mono --headless --path . --script tools/export_props.gd`, then `--import`. It never overwrites a file.

Exported now: AnimalPen, ArenaSign, FishingSpot, FlowerPatch, Mailbox, MuseumBoard, RequestBoard, SellCrate, ShopStall, TownFountain. Props that change with settings, seasons, state or random seeds (Rock, TownTree, FarmPlot, FestivalBooth, Maker, Portal, ...) stay in code; dropping a `.glb` for one still works, but then it has one fixed look.

## Characters

Each species uses `characters/<kind>.glb` instead of its code-built body when that file exists: `bear`, `bunny`, `cat`, `pup`, `fox`, `mouse`. Without the file, the code look stays.

- **Size and facing:** about 1.5 units tall, feet at 0, facing -Z (Blender: facing -Y before export). The code chibi has a 0.9-tall body and a head of radius 0.44 centered at 1.02. Outfits (scarf, overalls, dress, ...) are still placed for that body, so keep yours about the same size.
- **Colors:** a material named `Body` gets the player's chosen color and one named `Accent` gets the outfit color. Every other material keeps its base color, drawn in the toon style. A material named `noline` gets no outline.
- **Markers:** an empty named `Head` is where hats, glasses and the hood go, at the head's center. An empty named `HandR` holds the class weapon. Without them, the code positions are used.
- **Animation (optional):** clips named `idle` and `walk` play on their own. The chibi bounce, attack lunge and hurt squash are added on top, so a model without clips still moves.
- The model brings its own face, ears and tail, so the Eyes and Marks options don't change it.

## Audio

Every sound and song is synthesized in code (`scripts/core/Audio.cs`), so nothing here is required. To replace one, drop an `.ogg` with the same name in:

- `audio/sfx/<name>.ogg`: `click`, `blip`, `chat`, `swing`, `zap`, `bow`, `throw`, `heal`, `sparkle`, `hit`, `pop`, `hurt`, `down`, `revive`, `levelup`, `fanfare`, `pickup`, `craft`, `eat`, `splash`, `bite`, `catch`, `gather`, `portal`, `slam`, `emote`, `whistle`, `wedding`, `ending`, `sleep`, `morning`, `buy`, `drop`, `coins`, `gift`, `donate`
- `audio/music/<song>.ogg` (loops): `menu`, `town`, `home`, `meadow`, `forest`, `cave`, `arena`, `farm`

A level plays the song named in its `Music` field in the Inspector, or else the one named after its file (`Town.tscn` plays `town`; Cozy Lane plays `home`, Snowball Field plays `arena`). Players set music and sound volume in Settings.
