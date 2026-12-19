# Developing Bytebloom

Everything you need to build, test and change the game. For playing it, see [HOW_TO_PLAY.md](HOW_TO_PLAY.md).

## Run from source

Needs Godot 4.8 with .NET (`godot-mono`) and the .NET 10 SDK.

    dotnet run            # builds, then starts the game
    godot-mono -e         # open in the editor

Pick a name, species, color and hat, then **Solo**, **Host**, or **Join** (host's IP, UDP port 7777).

## Steam

With Steam running, **Host** opens a friends-only Steam lobby and the game traffic goes over Steam's relay network, so nobody forwards ports. Friends join with **Join Game** in the Steam friends list, or from an invite (**Invite friends** in the settings, Esc).

    tools/get_steam_api.sh   # once: downloads Valve's steam_api library into steam/ (not committed)

- Without that library, or without Steam running, the game works as before: Host and Join use IP.
- Bytebloom has no App ID of its own yet, so it uses Valve's test app **480 (Spacewar)**: friends see "Spacewar" in Steam, and Join Game only works while Bytebloom is already running (otherwise Steam starts Spacewar). Change `Steam.AppId` in `scripts/net/Steam.cs` once there is a real one.
- Code: `scripts/net/Steam.cs` (lobby, invites, join requests), `RelayPeer.cs` (a Godot multiplayer peer over Steam messages, host in the middle), `Transport.cs` (Steam, and plain UDP for tests).

## Tests

    tests/coop_test.sh    # headless host + 2 bots: join, chat, combat
    tests/story_test.sh   # story links, reachable endings, dead ends
    tests/life_test.sh    # host + client bots: shop, farm, sleep, sell crate, collection, gifts
    tests/cozy_test.sh    # host + client bots: mail, bugs, digging, requests, animals, the Mine, anvil, festival, merchant, stars
    tests/together_test.sh # host + client bots: a letter with a gift, a band, a firework, a campfire and a picnic; solo: a villager visits your house
    tests/farm_test.sh    # solo bots: building the farm, fruit trees, fertilizer, crows, dating and marrying a villager, the fishing minigame,
                          # decorating the town and your plot, the catalog, stamps, today's goals
    tests/lang_test.sh    # every language has every string, item name and story line
    tests/steam_test.sh   # the Steam co-op path without Steam (--fake-steam, UDP on this machine)

The tests use `godot-mono` from PATH; set `GODOT=/path/to/godot` to use another build.

## Project layout

    scenes/Main.tscn     game entry: menu, sessions
    scenes/levels/       one .tscn per level: Town → Meadow → Forest → Cave (boss), plus Lane, Farm, Snowfield, Mine, Beach (summer only, past the farm), Valley (Lantern Vale: its forest portal has `Needs = "finale_done"`, so it appears after the ending; `--var finale_done=1` opens it for testing)
    scripts/             one folder per feature; a feature's props (the nodes placed in levels) live with it
      core/              Main, Game (session + network), save, settings, input, palette, effects, audio, translations (L)
      net/               Steam lobby and relay peer
      player/            Player, Chibi model, Look, Pet, Pets (befriending), camera
      world/             World loader, Level, Sky, portals, base Prop, town pieces (TownHouse, TownTree, ...)
      enemies/           slimes
      items/             items, loot, bag UI, fishing, gathering, crafting stations, trading
      farm/              crops, the shared farm, farm plots and makers
      home/              player houses, furniture, beds, marriage
      shop/              coins, the shop, sell crate, merchant cart
      story/             dialogue runtime, story data + validator, dialogue UI, villagers, NPC spots, museum
      life/              farm animals, festivals, request board, mail, finds, projects, town rating, routines, guide
      rpg/               quests, the Mine, skills
      pvp/               arena and duels
      ui/                menu, HUD, chat, list windows
      bots/              self-playing bots the tests drive (--cozy-bot, --life-bot, --village-bot)
    data/story/          story JSON
    data/lang/           translations: Strings.resx (English), Strings.de.resx (German)
    assets/              models, textures, audio overrides (for artists, see assets/README.md)
    assets/shaders/      toon + outline shaders
    tests/               test scripts
    docs/                how to play, and this file
    packaging/           installer icons
    .github/             release workflow and its package script

## Editing levels

1. Run `dotnet build`, then `godot-mono -e` and open `scenes/levels/Town.tscn`.
2. Move, duplicate (Ctrl+D) or delete pieces. Add new ones from the Add Node dialog: `TownHouse`, `TownTree`, `TownFountain`, `Rock`, `Crystal`, `Portal`, `NpcSpot`, `FarmPlot`, `ShopStall`, `SellCrate`, `MuseumBoard`, `SleepSpot`. Give each `FarmPlot` in a level its own name: crops are saved by level, plot name and tile. Their colors, size, portal target and NPC id are in the Inspector.
3. Press **F6** to play the open level solo right away.

A level's root uses `scripts/world/Level.cs` and needs three children: `Environment` (WorldEnvironment), `Sun` (DirectionalLight3D) and `Spawn` (Marker3D). Add a `BossSpawn` (Marker3D) for the King Slime. The root's Inspector sets the level's title, difficulty, slime count and whether it is indoor (no day/night). To make a new level, duplicate one in the FileSystem dock, edit it, and point a `Portal` at it. The whole party travels together through portals.

## Writing story

All dialogue lives in `data/story/slice.json`: NPCs, nodes, choices with conditions (`"friend_mira>=2"`, `"!quest_goo"`), effects (`set`, `add`) and endings. Each NPC also has village-life data: `loves`, `likes` and `dislikes` (item ids for gifts), `birthday` (`[season 0-3, day]`), `daily` (small talk) and `thanks` (the item they give at 10 hearts). Story conditions can read `hearts_<npc>`, `museum_complete`, `museum_count` and `season` (0-3). Run `tests/story_test.sh` after editing.

Town villagers also have a `home` (a `TownHouse` node under `Houses` in `scenes/levels/Town.tscn`) and a `schedule`: a list of rules, and the first one whose `when` tokens all match today is the day they live. Tokens are `mon`..`sun`, `weekday`, `weekend`, `spring`..`winter`, `sunny`, `rain`, `windy` and `snow`. A rule's `plan` is a list like `"9:30 pond"`: from that hour they walk the roads there. Places are `home` (they go inside), `home:<villager>` (a visit at the door) or a `Marker3D` under `Places` in Town. Before their first entry they're still at home, and every plan ends with `home`. On festival days everyone goes to the festival. The story check reports unknown places, tokens and houses.

Heart events are ordinary story nodes `h2`, `h4`, `h6` (with a `_yes` reply) behind entries like `["hearts_hazel>=4", "!hazel_h4", "hazel_h2"]`, so they come in order and once each. A new villager needs `hearts_<id>` and `thanked_<id>` in `gameVars`. A villager with `"romance": true` can be dated and married (see `scripts/home/Marriage.cs`): the game sets `dating_<id>` and `married_<id>` (also in `gameVars`), and their story has `h8` and `h10` events behind `dating_<id>` (after `h6`), plus a `date` line for sweethearts and a `spouse` line once married. Small talk about yesterday comes from `Yesterday_<what>` strings (and optional `Yesterday_<what>_<villager>`); the game marks an activity with `G.Villagers.Did("<what>")`, see `Villagers.Activities`.

The main story, *The Heart of Puffwell*, keeps its choices in three variables: `spring_focus` (Mira, spring: 1 farm, 2 meadow, 3 cozy), `festival_plan` (Barnaby's meeting, summer or later: 1 fortify, 2 picnic, 3 trail) and `crystal_choice` (Pip, after the King Slime: 1 plaza, 2 greenhouse, 3 lanterns, 4 mercy). On Snowball Eve (winter) Mira's entry list picks the ending: the first matching line wins, so its order is the priority. `tests/story_test.sh` checks that every ending comes out for the right variables; `--story-ending "season=3,festival_plan=1,crystal_choice=2"` prints the ending for a set of variables.

## Translations

The game is in English and German. It follows the system language; Settings → Language switches it (saved in `settings.cfg`), and `--lang en|de` overrides both.

- **Game text** is in `data/lang/Strings.resx` (English, the fallback) and `data/lang/Strings.de.resx` (German), edited in Visual Studio / Rider or as XML. Code asks for it by key: `L.T("Shop_Bought", item, price)` fills `{0}`, `{1}`. Lists such as `Look_Hats` are one value split by `|`.
- **Item names** come from `scripts/items/Items.cs` in English; `Item_<id>` in a language's .resx translates them.
- **Story text** stays in `data/story/slice.json` in English. Keys translate it: `Story_<npc>_<node>` (what they say), `Story_<npc>_<node>_<n>` (choice n, from 0), `Daily_<npc>_<n>`, `Ending_<id>_Title` / `_Text` and `Tracker_<n>`. After adding story lines, add their translations too.
- **In co-op** each player reads their own language: the host sends messages as a key plus values (`L.Msg`), and the chat translates them on arrival.
- **New language:** copy `Strings.de.resx` to `Strings.<code>.resx`, translate it and add the code to `L.Languages`. The file is embedded in Bytebloom.dll (see Bytebloom.csproj), not a satellite assembly, which Godot doesn't load.

Run `tests/lang_test.sh` after editing: it lists missing keys, item names and story lines, and placeholders that don't match the English.

## README images

The README's logo, headings, buttons and screenshot frames are drawn in the game's own UI style by one script:

1. Take raw shots into a folder with the game's `--shot out.png` flag. `DebugArgs` in `scripts/core/Main.cs` lists the flags that set up a scene (`--at x,z` in the current level, `--time`, `--weather`, `--farm-demo`, `--projects`, `--stars`, `--animals`, ...); `--clean` hides the chat log and fps counter. For example:

       godot-mono --path . -- --solo --no-save --clean --level res://scenes/levels/Farm.tscn --animals --farm-demo --at 0,12 --shot raw/farm.png --shot-delay 6

2. Render: `godot-mono --path . --script tools/render_readme_art.gd -- raw`. It writes `docs/readme/` (logo, headings, buttons) and frames every shot in `raw/` into `docs/screenshots/`. To change a heading or button text, edit the lists at the top of the script.

## Releases

`.github/workflows/release.yml` runs in stages, each only after the one before it passed:

1. **Test:** every self-check in `tests/`.
2. **Version:** the tag (`v1.2.0` → 1.2.0), or `0.0.1-dev.<run>` for runs by hand.
3. **Build:** Godot exports Windows and Linux (the presets in `export_presets.cfg`) and [Velopack](https://velopack.io) packs them: `ByteRPG-win-x64-Setup.exe`, a portable zip, `ByteRPG-linux-x64.AppImage`, and a plain Linux tarball.
4. **Release:** a GitHub release with those files. `v1.3.0-beta.1` tags become pre-releases.
5. **Arch repo:** the PKGBUILDs in `packaging/arch-repo/` go to [DevStarByte/arch-repo](https://github.com/DevStarByte/arch-repo), which builds and signs them for the `[devstarbyte]` pacman repo: `byterpg-beta` on every tag, `byterpg` on stable ones. It needs the secret `ARCH_REPO_TOKEN` (a fine-grained token with "Contents: read and write" on arch-repo); without it the job only warns.

Push a tag to run every stage; run it by hand (Actions → Release → Run workflow) for the first three only, with the downloads as artifacts of the run.

Installed copies update themselves (`scripts/core/Updater.cs`, [Velopack](https://docs.velopack.io)): a few seconds after the game starts it looks at the latest GitHub release, downloads a newer version in the background, and installs it the next time the game starts, or right away with "Restart to update" in the settings. Copies run from the editor or `dotnet build` never update. To try an update without GitHub, package two versions into one folder and start the older one with `BYTERPG_UPDATE_SOURCE=<that folder>` and `-- --check-update`.

To build one locally: install Godot's export templates (Editor → Manage Export Templates), `dotnet tool install -g vpk`, then `GODOT=/path/to/godot bash .github/scripts/package.sh win-x64 0.0.1 dist`.

## Roadmap

See [ROADMAP.md](../ROADMAP.md).
