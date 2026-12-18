#!/usr/bin/env bash
# Farm-and-village self-check: a host bot runs a whole day loop (shop, plant, water, sleep, harvest, sell crate,
# payout, collection, gift) while a joining bot checks that the date, collection and hearts reach it.
# Usage: tests/life_test.sh   (needs godot-mono on PATH, or GODOT=path, and a free UDP port (random, or PORT=n))
set -u
cd "$(dirname "$0")/.."
PORT=${PORT:-$((20000 + RANDOM % 20000))}
GODOT=${GODOT:-godot-mono}
LOG=$(mktemp -d)
dotnet build -v q -nologo >/dev/null || { echo "FAIL: build"; exit 1; }

$GODOT --headless --path . -- --no-save --lang en --port $PORT --host --name Farmy --life-bot --easy-pets --quit-in 30 >"$LOG/host.log" 2>&1 &
sleep 2
$GODOT --headless --path . -- --no-save --lang en --port $PORT --join 127.0.0.1 --name Visitor --life-bot --quit-in 28 >"$LOG/c1.log" 2>&1 &
wait

fail=0
check() { if grep -qE "$2" "$LOG/$1"; then echo "ok   $1: $3"; else echo "FAIL $1: $3"; fail=1; fi; }
check host.log "bought [a-z_]+_seeds for" "buys seeds at the shop"
check host.log "bot: has 3 " "three seed packets in the bag"
check host.log "planted .*Field0\|0" "plants with F"
check host.log "watered .*Field0\|0" "waters with F"
check host.log "planted .*Field0\|1" "plants by clicking seeds in the bag"
check host.log "sleep: Farmy True" "goes to bed"
check c1.log "level: res://scenes/levels/Farm.tscn" "the client walks to the farm on its own (players can be in different levels)"
check host.log "level unloaded: res://scenes/levels/Town.tscn" "the host keeps a level only while someone is in it"
check host.log "new day: Spring 2" "sleeping starts a new day"
check host.log "farm: 1 of 2 crops grew" "only the watered crop grew"
check host.log "harvested " "harvests a ripe crop"
check host.log "sold [a-z_]+ x1 for [0-9]+ by Farmy" "sells at the crate"
check host.log "payout [0-9]+ to Farmy" "crate pays out next morning"
check host.log "donated fish by Farmy \(1/" "donates to the collection"
check host.log "gift berry to mira by Farmy: tier 2, hearts 2" "a liked gift gives 2 hearts"
check host.log "bot: hearts_mira 2" "second gift the same day is refused"
check c1.log "bot client: date Spring 3, Year 1, collection 1, hearts_mira 2" "client sees date, collection and hearts"
check host.log "pet befriended: harvest pet 1 by Farmy" "harvesting befriends the chick (--easy-pets)"
check host.log "look: Farmy pet 1" "the first pet joins at once"
check c1.log "look: Farmy pet 1" "others see the new pet"
check host.log "pet befriended: gift pet 3 by Farmy" "gifts befriend the puff"
check host.log "bot: pets 1,3" "befriended pets reach their owner"
check c1.log "look: Farmy pet 3" "switching pets in the bag shows for everyone"
if grep -hE "ERROR|Unhandled exception" "$LOG"/*.log | grep -v "Unable to send packet on channel 0, max channels: 0"; then echo "FAIL: errors in logs ($LOG)"; fail=1; fi
[ $fail = 0 ] && echo "PASS" || echo "logs in $LOG"
exit $fail
