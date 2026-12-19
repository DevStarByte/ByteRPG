#!/usr/bin/env bash
# Farm-life self-check: a solo bot builds on the farm (fences, one coop, a silo, a scarecrow), grows a cherry tree
# and picks it, fertilizes a turnip, lets crows in on a summer night, courts and marries a villager; a second solo
# game fishes with the reel-in minigame; a third decorates the town and its own plot, orders from the catalog, earns
# a stamp and reads today's goals. The farm bot's scrapbook keeps the big days, and photo mode hides the HUD.
# The farm bot also reaches Farming 5 and picks the Tiller profession.
# Usage: tests/farm_test.sh   (needs godot-mono on PATH, or GODOT=path, and free UDP ports (random, or PORT=n))
set -u
cd "$(dirname "$0")/.."
PORT=${PORT:-$((20000 + RANDOM % 20000))}
GODOT=${GODOT:-godot-mono}
LOG=$(mktemp -d)
dotnet build -v q -nologo >/dev/null || { echo "FAIL: build"; exit 1; }

$GODOT --headless --path . -- --no-save --lang en --port $PORT --solo --name Farmy --farm-bot --quit-in 85 >"$LOG/farm.log" 2>&1 &
$GODOT --headless --path . -- --no-save --lang en --port $((PORT + 1)) --solo --travel "res://scenes/levels/Farm.tscn@1" --fish 4 --quit-in 40 >"$LOG/fish.log" 2>&1 &
$GODOT --headless --path . -- --no-save --lang en --port $((PORT + 2)) --solo --name Decky --yard-bot --quit-in 40 >"$LOG/yard.log" 2>&1 &
wait

fail=0
check() { if grep -qE "$2" "$LOG/$1"; then echo "ok   $1: $3"; else echo "FAIL $1: $3"; fail=1; fi; }
nope() { if grep -qE "$2" "$LOG/$1"; then echo "FAIL $1: $3"; fail=1; else echo "ok   $1: $3"; fi; }
check farm.log "built fence at" "builds a fence on the farm"
check farm.log "build refused: fence: Not enough room" "can't build on top of something"
check farm.log "build refused: coop: The farm only has room for one" "only one coop"
if [ "$(grep -c "build refused: fence" "$LOG/farm.log")" = 2 ]; then echo "ok   farm.log: can't build in front of the machines"; else echo "FAIL farm.log: can't build in front of the machines"; fail=1; fi
check farm.log "bot: built coop 1 silo 1, bag coop 1" "the coop and silo count, the second coop stays in the bag"
check farm.log "bot: tree prompt \[F\] Pick Cherry x[1-3]" "a grown cherry tree has fruit in spring"
check farm.log "picked cherry x[1-3]" "picks the cherries"
check farm.log "fertilized .*Field2\|0" "fertilizes a tile"
check farm.log "harvested turnip(_silver|_gold)? x[23]" "a fertilized turnip gives one more"
check farm.log "crows ate [1-9]" "crows come on a summer night"
nope farm.log "crow ate .*Field[01]\|" "the scarecrow keeps them off the fields near it"
check farm.log "smiles kindly, but would rather stay good friends" "a villager who isn't for courting says no kindly"
check farm.log "isn't ready yet. Come back at 8 hearts" "no bouquet before 8 hearts"
check farm.log "dating: Farmy \+ " "a bouquet at 8 hearts makes sweethearts"
check farm.log "bot: start after bouquet h8" "the 8-heart event comes next"
check farm.log "isn't ready yet. Come back at 10 hearts" "no pendant before 10 hearts"
check farm.log "married: Farmy \+ " "a pendant at 10 hearts: married"
check farm.log "wedding: ceremony for Farmy \+ " "the wedding ceremony plays in town"
check farm.log "wedding: done" "and ends, letting the couple go"
check farm.log "bot: start after wedding spouse, spouse npc:" "the spouse talks like a spouse"
check farm.log "spouse morning: " "a villager spouse has a morning round"
check farm.log "scrapbook: .* sweethearts now" "the scrapbook keeps the day you started dating"
check farm.log "scrapbook: .*married" "and the wedding"
check farm.log "bot: photo True chat shown False, scrapbook 2" "photo mode hides the HUD"
check farm.log "bot: photo False chat shown True" "and brings it back"
check farm.log "bot: path pending \(0, 0\)" "Farming 5 offers a path"
check farm.log "bot: tiller True rancher False, 10 turnips pay ([0-9]+) instead of" "picks Tiller once, the second pick is refused"
read -r paid base < <(grep -oE "10 turnips pay [0-9]+ instead of [0-9]+" "$LOG/farm.log" | grep -oE "[0-9]+" | sed -n '2p;3p' | tr '\n' ' ')
if [ "${paid:-0}" -gt "${base:-0}" ]; then echo "ok   farm.log: Tiller crops sell for more ($paid > $base)"; else echo "FAIL farm.log: Tiller crops sell for more"; fail=1; fi
check farm.log "bot: bedtime A note on your pillow from " "a married player gets a note at bedtime"
check farm.log "bot: farm done" "the farm bot finished"
check fish.log "hooked " "a bite is hooked"
check fish.log "fish fight [a-z_]+: landed" "the reel-in minigame lands a fish"
check yard.log "bot: today line Today: [0-9] requests on the board" "after the guide, the goal line lists today's requests"
check yard.log "built flower_bed at" "puts a flower bed out in town"
check yard.log "build refused: coop: That only goes on the farm" "a coop only goes on the farm"
check yard.log "build refused: park_bench: Not enough room" "nothing goes right in front of the shop"
check yard.log "ordered lamp for" "orders a lamp it owned once from the catalog"
check yard.log "bot: bag lamp 1, crystal lamp 0" "never-owned things can't be ordered"
check yard.log "stamp angler for Decky" "25 fish earn the Angler stamp"
check yard.log "built hedge at" "a hedge goes beside your own house"
check yard.log "build refused: hedge: You can decorate outdoors" "but not by a neighbour's"
check yard.log "snowman rolled by Decky" "F on open snow in winter rolls a snowman"
check yard.log "snowman refused: Decky has one" "one snowman in the bag at a time"
check yard.log "bot: snowmen placed 1 bag 0" "a snowman goes down in town"
check yard.log "bot: after spring snowmen 0" "spring melts it"
check yard.log "bot: in the pond swimming True" "in summer you swim in the pond"
check yard.log "bot: out of the pond swimming False" "and stop on dry land"
check yard.log "bot: chest holds wood 3, bag wood 2, window chest" "a chest in your room keeps what you put in"
check yard.log "bot: chest picked up, bag wood 5 chest 1" "picking a chest up empties it into the bag"
check yard.log "bot: kitchen near True" "a Little Kitchen goes in your room"
check yard.log "recipe learned: shortcake" "a villager's letter writes a recipe into the book"
check yard.log "bot: kitchen omelet 1 shortcake 1 gold strawberries 0, book 1" "the kitchen cooks pot and book recipes, gold crops count"
check yard.log "bot: yard done" "the yard bot finished"
nope yard.log "ERROR|Unhandled exception" "no errors in the decorating game"
nope farm.log "ERROR|Unhandled exception" "no errors in the farm game"
nope fish.log "ERROR|Unhandled exception" "no errors in the fishing game"
[ $fail = 0 ] && echo PASS || echo "logs in $LOG"
exit $fail
