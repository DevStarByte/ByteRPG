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
| Talk | F | A / Cross |
| Pick answer | 1–4 or click | — |
| Chat | Enter | Back / Select |

## Tests

    tests/coop_test.sh    # headless host + 2 bots: join, chat, combat
    tests/story_test.sh   # story links, reachable endings, dead ends

## Writing story

All dialogue lives in `story/slice.json`: NPCs, nodes, choices with conditions (`"friend_mira>=2"`, `"!quest_goo"`), effects (`set`, `add`) and endings. Run `tests/story_test.sh` after editing.

See [PLAN.md](PLAN.md) for the roadmap. MIT licensed.
