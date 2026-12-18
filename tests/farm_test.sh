#!/usr/bin/env bash
# Farm-life self-check: a solo bot builds on the farm (fences, one coop, a silo, a scarecrow), grows a cherry tree
# and picks it, fertilizes a turnip, lets crows in on a summer night, courts and marries a villager; a second solo
# game fishes with the reel-in minigame.
# Usage: tests/farm_test.sh   (needs godot-mono on PATH, or GODOT=path, and free UDP ports (random, or PORT=n))
set -u
cd "$(dirname "$0")/.."
PORT=${PORT:-$((20000 + RANDOM % 20000))}
GODOT=${GODOT:-godot-mono}
LOG=$(mktemp -d)
dotnet build -v q -nologo >/dev/null || { echo "FAIL: build"; exit 1; }

$GODOT --headless --path . -- --no-save --lang en --port $PORT --solo --name Farmy --farm-bot --quit-in 50 >"$LOG/farm.log" 2>&1 &
$GODOT --headless --path . -- --no-save --lang en --port $((PORT + 1)) --solo --travel "res://scenes/levels/Farm.tscn@1" --fish 4 --quit-in 40 >"$LOG/fish.log" 2>&1 &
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
check farm.log "harvested turnip x[23]" "a fertilized turnip gives one more"
check farm.log "crows ate [1-9]" "crows come on a summer night"
nope farm.log "crow ate .*Field[01]\|" "the scarecrow keeps them off the fields near it"
check farm.log "smiles kindly, but would rather stay good friends" "a villager who isn't for courting says no kindly"
check farm.log "isn't ready yet. Come back at 8 hearts" "no bouquet before 8 hearts"
check farm.log "dating: Farmy \+ " "a bouquet at 8 hearts makes sweethearts"
check farm.log "bot: start after bouquet h8" "the 8-heart event comes next"
check farm.log "isn't ready yet. Come back at 10 hearts" "no pendant before 10 hearts"
check farm.log "married: Farmy \+ " "a pendant at 10 hearts: married"
check farm.log "bot: start after wedding spouse, spouse npc:" "the spouse talks like a spouse"
check farm.log "spouse morning: " "a villager spouse has a morning round"
check farm.log "bot: farm done" "the farm bot finished"
check fish.log "hooked " "a bite is hooked"
check fish.log "fish fight [a-z_]+: landed" "the reel-in minigame lands a fish"
nope farm.log "ERROR|Unhandled exception" "no errors in the farm game"
nope fish.log "ERROR|Unhandled exception" "no errors in the fishing game"
[ $fail = 0 ] && echo PASS || echo "logs in $LOG"
exit $fail
