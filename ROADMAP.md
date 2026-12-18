# Bytebloom roadmap: cute low-poly 3D chibi co-op RPG (Godot 4)

## Vision
- Cozy, pastel, anime-cute world with our own original characters, no Hello Kitty IP
- Play solo, or co-op with 1–8 friends in the same world
- Low-poly look: low-poly 3D at full resolution, toon banded light, soft outlines (no forced pixel filter)
- Native on Linux and Windows (Steam Deck friendly)

## Tech choices
- Language: C# with godot-mono (uses the .NET SDK you already have); builds with `dotnet build`
- Project lives in git from day one
- Co-op: one player hosts and friends join by IP; the host's game is the server, so no separate server program
- Solo is the same game with nobody else joining; it plays offline with no extra code path
- Godot high-level multiplayer (ENet), capped at 8 players; the host decides combat, loot and story
- Keyboard/mouse and gamepad both work from the start

## Milestone 1: first playable
- Renderer: toon shader, outline shader, pastel palette
- Placeholder chibi built in code: big round head, small body, eyes, a pastel color you pick
- Main menu and character creator: name, species (bear, bunny, cat, pup), color, hat, class, live 3D preview; Solo / Host / Join (IP)
- Classes: Guardian (sword, tanky), Mage (ranged bolts), Ranger (bow, fast), Healer (heals friends)
- One cozy starting area: grass, paths, houses, trees, a fountain
- Walk with WASD or a stick, third-person camera, friends' movement smoothed
- Name tags and a simple chat
- Slimes that wander, chase and bounce; bop them, and they poof into stars; HP bars, respawn at the fountain
- Self-check: a headless test where a host and a joining bot see each other

## Milestone 2: vertical slice (the whole game in miniature)
- One town, 2 NPCs with multiple-choice dialogue, one short quest, 2 endings
- Playable start to finish in co-op before anything grows; if it isn't fun here, fix it here

## Story: multiple-choice NPCs and different endings
- Dialogue boxes with 2–4 answer choices and the NPC's chibi portrait
- Conversations are stored as JSON files (lines, choices, conditions, effects), so writing story needs no code
- Each choice can set story flags (helped_mira, betrayed_bun) and raise or lower your friendship with that NPC
- Flags unlock or close off quests, change what other NPCs say, and open different paths
- 3–4 key NPCs, each with a path you can side with; the final event checks flags and friendship to pick the ending
- Example endings: the cozy kingdom is saved, the cloud city falls, everyone runs away together, or a secret one
- Co-op: whoever talks picks the answer and everyone else sees it live (or optionally a party vote, with the host breaking ties)
- Story flags are world state that lives on the host and is saved with the world
- Self-check: a test that walks every dialogue file and checks that each ending is reachable and no choice leads nowhere

## Milestone 3: RPG layer and world
- XP, levels and stats; drops, inventory and equipment
- More customizing: outfits, more hats and species, unlockable cosmetics
- A pet companion that follows you, can be dressed up, and helps a little in fights
- More areas (meadow, forest, cave) and a boss; enemies get stronger as more players join
- Day/night cycle and weather (sunsets, rain, cherry-blossom wind)

## Milestone 4: cozy life
- Fishing and cooking (food gives small buffs)
- Crafting: turn materials from slimes, fishing and gathering into gear, furniture, outfits and pet accessories
- Trading between players: a trade window where both sides confirm, handled by the host so items can't be duplicated
- PvP that's opt-in only: friendly duels you challenge someone to, plus a small arena minigame (snowball fight, pillow brawl)
- A shared home in town that the group decorates together
- Emotes, plus a revive mechanic for downed friends

## Milestone 5: keep and share progress
- Save and load characters locally, and bring your character, outfits and pet into a friend's world
- Host saves the world state, including story flags, the shared home and which ending was reached
- Ending gallery: endings you've seen are unlocked in the main menu
- One-click joining from the Steam friends list (Steam networking), so no port forwarding

## Milestone 6: art pass
- Real low-poly chibi models (Blender, or commissioned art)
- Animations, particles, music and sound effects

## Milestone 7: Home & life
- Your own house on a plot, with colors, door and windows you choose
- House interiors you walk into, and a decorating mode with grid snapping and rotation
- Wallpaper and floors, a bigger furniture catalog, gathering wood, fruit and stone
- Expand the house with more rooms; visit friends' homes in co-op
- Marry another player (opt-in, with a crafted Promise Pendant) and live together in one shared house

## Milestone 8: farm and village life
- Calendar: days, four 14-day seasons, years; sleep in a bed to start the next morning (everyone in co-op)
- Seasonal weather (blossom wind, falling leaves, snow), tree and grass colors, seasonal fish
- Coins, a town shop with seasonal seeds and daily-changing furniture, a sell crate that pays out overnight
- A shared farm: plant, water (or let the rain do it), grow day by day, harvest; regrowing crops; crops wither out of season
- Villager life: daily gifts with loves and dislikes, hearts, birthdays, daily small talk, a best-friend reward
- A collection board for every fish and crop, with who donated what
- Self-check: a host and client bot run a whole day loop (tests/life_test.sh)

## Milestone 9: a cozy mix of farm sim, life sim and RPG
- Farm animals: chickens, cows and sheep in a pen on the farm; pet them daily for hearts, collect eggs, milk and wool; upgrade the pen for more animals
- Festivals on set days each season: egg hunt, fishing derby, harvest fair, star night, each with a prize
- Request board in town: three villager requests a day for coins and hearts
- Town projects: building sites everyone fills over time (garden, wishing well, market stall, lamp posts, then a statue); each is built in town and gives a small perk
- Newcomers: villagers who move to town the morning after their project is built (Juniper, Bramble, Nimbus), with gifts, birthdays, small talk and requests like everyone else
- Overnight machines on the farm (preserves jars, cheese presses), sprinklers from the anvil, a morning summary of what's new today, villagers with a daily routine around the plaza
- Tools: watering cans that water more tiles, pickaxes for deeper ore, a better fishing rod, made at the anvil from ore
- Bug catching with a net (seasonal bugs, day and night ones) and digging spots with a shovel (fossils, coins, seeds); both fill the collection board
- Mail: a mailbox in town with letters from villagers (hearts milestones, birthdays, festivals), some with gifts
- Cozy surprises: a traveling merchant on random days, one-time lost items to return, shooting stars to wish on at night
- Quests: a quest log (J) with multi-step villager quests and rewards
- The Mine: floors to go down with ladders, ore by depth, tougher slimes, a checkpoint every 5 floors
- Gear tiers: copper, iron and gold weapons and outfits made from ore at the anvil
- Skills: farming, fishing, gathering and combat level up as you play and give small perks
- House: a third expansion, a bigger upstairs room
- Self-check: a bot runs through the new loop (tests/cozy_test.sh)

## Milestone 10: cozy extras
Quality of life
- Storage chests: a chest you craft and place in your room, a pantry or closet to decorate around
- Sorting the bag by kind (crops, fish, furniture, ...)
- A map of the world: town, Cozy Lane, farm, meadow, forest, cave and the mine, with where your friends are
- A weather forecast for tomorrow (a TV or a notice board: "rain tomorrow, skip watering")

Together in co-op
- Instruments: play music with friends, a village band, a serenade
- Hang out: picnics, a campfire to sit at and roast marshmallows, fireworks
- Letters between players, with a gift attached
- Villagers drop by your house and say something about how you decorated

Seasonal touches
- Snowmen in winter, kites in spring, umbrellas in the rain, swimming or a boat on the pond in summer
- Fireworks at a festival, a New Year countdown at the end of winter

Depth for long-term players
- Crop quality (normal, silver, gold) that rewards care without punishing anyone
- Cooking: a small kitchen at home and a recipe book filled from villagers' letters
- A bedtime moment: a short scene when you sleep (a memory, a story hint, a note from your partner)

## Never
- Dedicated servers, accounts, matchmaking

## Not in scope for now
- More than 8 players, mobile, procedurally generated worlds
