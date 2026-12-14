# ByteRPG

A cute low-poly 3D chibi co-op RPG. Play solo or with up to 8 friends. Built with Godot 4.8 (.NET) and C#.

## Run

Needs Godot 4.8 with .NET (`godot-mono`) and the .NET 10 SDK.

    dotnet run            # builds, then starts the game
    godot-mono -e         # open in the editor

Pick a name, species, color, hat and class, then **Solo**, **Host**, or **Join** (host's IP, UDP port 7777).

## Controls

| Action | Keyboard / mouse | Gamepad |
|---|---|---|
| Move | WASD / arrows | Left stick |
| Turn camera | Q / E, right-drag | Right stick |
| Attack | Space / left click | X / Square |
| Talk, fish, cook/craft, revive, pick up | F | A / Cross |
| Bag (equip, eat, place furniture) | I / Tab | Y / Triangle |
| Trade with a friend | T | — |
| Challenge to a duel | G | — |
| Emotes | Z / X / C / V | D-pad |
| Pick answer | 1–4 or click | — |
| Chat | Enter | Back / Select |

## Tests

    tests/coop_test.sh    # headless host + 2 bots: join, chat, combat
    tests/story_test.sh   # story links, reachable endings, dead ends

## Project layout

    scenes/Main.tscn     game entry: menu, sessions
    levels/              one .tscn per level: Town → Meadow → Forest → Cave (boss)
    scripts/core/        Main, Game (session + network), input, palette, effects
    scripts/player/      Player, Chibi model, Look, Pet, camera
    scripts/world/       World loader, Level, Sky, town pieces (TownHouse, TownTree, ...)
    scripts/enemies/     slimes
    scripts/items/       items, loot, bag UI
    scripts/story/       dialogue runtime, story data + validator, dialogue UI
    scripts/ui/          menu, HUD, chat
    shaders/             toon + outline shaders
    data/story/          story JSON
    assets/              models, textures, audio (for artists)
    tests/               test scripts

## Editing levels

1. Run `dotnet build`, then `godot-mono -e` and open `levels/Town.tscn`.
2. Move, duplicate (Ctrl+D) or delete pieces. Add new ones from the Add Node dialog: `TownHouse`, `TownTree`, `TownFountain`, `Rock`, `Crystal`, `Portal`, `NpcSpot`. Their colors, size, portal target and NPC id are in the Inspector.
3. Press **F6** to play the open level solo right away.

A level's root uses `scripts/world/Level.cs` and needs three children: `Environment` (WorldEnvironment), `Sun` (DirectionalLight3D) and `Spawn` (Marker3D). Add a `BossSpawn` (Marker3D) for the King Slime. The root's Inspector sets the level's title, difficulty, slime count and whether it is indoor (no day/night). To make a new level, duplicate one in the FileSystem dock, edit it, and point a `Portal` at it. The whole party travels together through portals.

## Writing story

All dialogue lives in `data/story/slice.json`: NPCs, nodes, choices with conditions (`"friend_mira>=2"`, `"!quest_goo"`), effects (`set`, `add`) and endings. Run `tests/story_test.sh` after editing.

See [PLAN.md](PLAN.md) for the roadmap. MIT licensed.
