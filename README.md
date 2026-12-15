# ByteRPG

A cute low-poly 3D chibi co-op RPG. Play solo or with up to 8 friends. Built with Godot 4.8 (.NET) and C#.

## Run

Needs Godot 4.8 with .NET (`godot-mono`) and the .NET 10 SDK.

    dotnet run            # builds, then starts the game
    godot-mono -e         # open in the editor

Pick a name, species, color, hat and class, then **Solo**, **Host**, or **Join** (host's IP, UDP port 7777).

## Controls & how to play

See **[CONTROLS.md](CONTROLS.md)**: all keys and gamepad buttons, classes, fishing, cooking, crafting, trading, duels, the world and the story.

## Tests

    tests/coop_test.sh    # headless host + 2 bots: join, chat, combat
    tests/story_test.sh   # story links, reachable endings, dead ends
    tests/life_test.sh    # host + client bots: shop, farm, sleep, sell crate, collection, gifts

The tests use `godot-mono` from PATH; set `GODOT=/path/to/godot` to use another build.

## Project layout

    scenes/Main.tscn     game entry: menu, sessions
    levels/              one .tscn per level: Town → Meadow → Forest → Cave (boss), plus Lane, Farm, Snowfield
    scripts/core/        Main, Game (session + network), input, palette, effects, audio
    scripts/player/      Player, Chibi model, Look, Pet, camera
    scripts/world/       World loader, Level, Sky, town pieces (TownHouse, TownTree, ...)
    scripts/enemies/     slimes
    scripts/items/       items, loot, bag UI, fishing, crafting, trading
    scripts/farm/        crops and the shared farm
    scripts/shop/        coins, the shop and the sell crate
    scripts/story/       dialogue runtime, story data + validator, dialogue UI, villager life (gifts, collection)
    scripts/ui/          menu, HUD, chat
    shaders/             toon + outline shaders
    data/story/          story JSON
    assets/              models, textures, audio overrides (for artists, see assets/README.md)
    tests/               test scripts

## Editing levels

1. Run `dotnet build`, then `godot-mono -e` and open `levels/Town.tscn`.
2. Move, duplicate (Ctrl+D) or delete pieces. Add new ones from the Add Node dialog: `TownHouse`, `TownTree`, `TownFountain`, `Rock`, `Crystal`, `Portal`, `NpcSpot`, `FarmPlot`, `ShopStall`, `SellCrate`, `MuseumBoard`, `SleepSpot`. Give each `FarmPlot` in a level its own name: crops are saved by level, plot name and tile. Their colors, size, portal target and NPC id are in the Inspector.
3. Press **F6** to play the open level solo right away.

A level's root uses `scripts/world/Level.cs` and needs three children: `Environment` (WorldEnvironment), `Sun` (DirectionalLight3D) and `Spawn` (Marker3D). Add a `BossSpawn` (Marker3D) for the King Slime. The root's Inspector sets the level's title, difficulty, slime count and whether it is indoor (no day/night). To make a new level, duplicate one in the FileSystem dock, edit it, and point a `Portal` at it. The whole party travels together through portals.

## Writing story

All dialogue lives in `data/story/slice.json`: NPCs, nodes, choices with conditions (`"friend_mira>=2"`, `"!quest_goo"`), effects (`set`, `add`) and endings. Each NPC also has village-life data: `loves`, `likes` and `dislikes` (item ids for gifts), `birthday` (`[season 0-3, day]`), `daily` (small talk) and `thanks` (the item they give at 10 hearts). Story conditions can read `hearts_<npc>` and `museum_complete`. Run `tests/story_test.sh` after editing.

See [PLAN.md](PLAN.md) for the roadmap. MIT licensed.
