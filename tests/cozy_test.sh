#!/usr/bin/env bash
# Cozy-mix self-check: a host bot runs through mail, tools, bugs and digging, the request board, the anvil, skills,
# farm animals over a night, the mine, a festival, the traveling merchant and a shooting star, while a joining bot
# checks that the animals, the mine depth, the quests and its own mail reach it.
# Usage: tests/cozy_test.sh   (needs godot-mono on PATH, or GODOT=path, and a free UDP port (random, or PORT=n))
set -u
cd "$(dirname "$0")/.."
PORT=${PORT:-$((20000 + RANDOM % 20000))}
GODOT=${GODOT:-godot-mono}
LOG=$(mktemp -d)
dotnet build -v q -nologo >/dev/null || { echo "FAIL: build"; exit 1; }

$GODOT --headless --path . -- --no-save --lang en --port $PORT --host --name Cozy --cozy-bot --quit-in 42 >"$LOG/host.log" 2>&1 &
sleep 2
$GODOT --headless --path . -- --no-save --lang en --port $PORT --join 127.0.0.1 --name Friend --cozy-bot --quit-in 40 >"$LOG/c1.log" 2>&1 &
# greenhouse: the last night of spring with every crop planted (--farm-demo), with and without all town projects
season() { $GODOT --headless --path . -- --no-save --lang en --port $((PORT + $1)) --solo --travel "res://scenes/levels/Farm.tscn@1" --farm-demo $2 --day 13 --time 0.247 --quit-in 12 >"$LOG/season$1.log" 2>&1; }
season 1 "" &
season 2 --projects &
# seasonal touches: 11 s before midnight on Winter 14 (the countdown, then New Year fireworks); a festival evening in town
$GODOT --headless --path . -- --no-save --lang en --port $((PORT + 3)) --solo --day 55 --time 0.995 --quit-in 18 >"$LOG/newyear.log" 2>&1 &
$GODOT --headless --path . -- --no-save --lang en --port $((PORT + 4)) --solo --day 7 --time 0.9 --quit-in 8 >"$LOG/fest.log" 2>&1 &
wait

fail=0
check() { if grep -qE "$2" "$LOG/$1"; then echo "ok   $1: $3"; else echo "FAIL $1: $3"; fail=1; fi; }
check host.log "bot: mail [1-9]" "a welcome letter waits at the mailbox"
check host.log "bot: mail after taking 0" "taking the letters empties the mailbox"
check host.log "bought net for" "buys a bug net at the shop"
check host.log "found bug [a-z_]+ x1" "catches a bug"
check host.log "found dig [a-z_]+ x[0-9]+" "digs up a sparkly spot"
check host.log "request done: " "fulfills a request on the board"
check host.log "project garden: Cozy gave flower x5$" "brings part of a town project"
check host.log "project garden: Cozy gave wood x10, built" "finishes the flower garden"
check host.log "bot: garden built True, flowers left 0" "the garden is built and took exactly what it needed"
if grep -q "project statue" "$LOG/host.log"; then echo "FAIL host.log: the statue took items while locked"; fail=1; else echo "ok   host.log: the statue stays locked"; fi
check host.log "moved in: juniper" "a newcomer moves in the morning after their project is built"
check host.log "bot: residents mira,barnaby,pip,willow,juniper,hazel,quill,marigold,poppy,gus,iris$" "only that newcomer lives in town"
check host.log "maker Jar1: filled strawberry x3" "puts strawberries in a preserves jar"
if [ "$(grep -c "maker Jar1: " "$LOG/host.log")" = 2 ]; then echo "ok   host.log: a working jar can't be emptied early"; else echo "FAIL host.log: a working jar can't be emptied early"; fail=1; fi
check host.log "sprinkler placed at .*Field0\\|1" "sets a sprinkler down next to a crop"
check host.log "farm: [0-9]+ of [0-9]+ crops grew, 0 withered, 1 sprinkled" "the sprinkler waters the crop overnight"
check host.log "today: festival False, merchant (True|False), makers 2, ripe 0" "the morning summary counts the ready jar and loom"
check host.log "bot: preserves 3" "takes three jars of strawberry preserves the next morning"
check season1.log "farm: [0-9]+ of [0-9]+ crops grew, [1-9][0-9]* withered" "out-of-season crops wither when summer starts"
check season2.log "farm: [0-9]+ of [0-9]+ crops grew, 0 withered" "with the greenhouse built nothing withers"
# --farm-demo leaves every other crop dry: fewer grew than are still there, so a missed watering only pauses a crop
if grep -E "farm: [0-9]+ of [0-9]+ crops grew" "$LOG/season2.log" | awk '{exit !($2 < $4)}'; then echo "ok   season2.log: dry crops wait instead of dying"; else echo "FAIL season2.log: dry crops wait instead of dying"; fail=1; fi
check host.log "maker Loom1: filled wool x2" "puts wool on the loom"
check host.log "bot: cloth 2" "takes two soft cloths off the loom the next morning"
check host.log "bot: requests 3, with bell tower 4" "the bell tower adds a fourth daily request"
check host.log "bot: pickaxe tier 1" "makes a copper pickaxe at the anvil"
check host.log "skill up: fishing 1" "fishing goes up a skill level"
check host.log "bought chicken \(1\)" "buys a chicken"
check host.log "petted chicken 0: hearts 1" "pets the chicken"
check host.log "adopted farm pet dog" "adopts the farm's dog at the pen gate"
check host.log "petted dog 0: hearts 1" "the dog trots over and gets petted"
check host.log "animals made 1 things" "the petted chicken lays an egg overnight"
check host.log "bot: eggs 1" "collects the egg at the pen"
check host.log "mined [a-z_]+ x[0-9]+ on floor 1" "breaks an ore rock in the mine"
check host.log "bot: mine floor 2, deepest 2" "takes the ladder down to floor 2"
check host.log "bot: festival eggs hidden 12" "eggs are hidden in town on the egg hunt"
check host.log "festival prize egg_basket" "trades painted eggs for the festival prize"
check host.log "merchant sold [a-z_]+ for" "buys from the traveling merchant"
check host.log "bot: star fragments 1" "wishes on a shooting star"
check newyear.log "new year countdown 10" "the New Year countdown starts at 10 before midnight on Winter 14"
check newyear.log "new year countdown 1$" "it counts down to 1"
check newyear.log "new year!" "midnight wishes a happy New Year"
check newyear.log "^firework" "fireworks after midnight"
check fest.log "^firework" "fireworks over town on a festival evening"
check host.log "quest open: bloom" "a quest opens"
check host.log "guide: step 0 talk" "a new player's guide starts with saying hi"
check host.log "bot: guide step 3$" "talking, the letter and planting finish the first three guide goals"
check c1.log "guide: step 0 talk" "a joining friend gets their own guide"
check host.log "bot: quests bloom:1/1" "catching a bug counts for the quest"
check c1.log "bot client: animals 1, deepest 2, quests open [1-9]" "a client sees the animals, the mine and the quests"
check c1.log "mail [1-9]" "a client gets its own welcome letter"
check c1.log "projects built 1, juniper here True" "a client sees the finished project and the newcomer"
errs=$(grep -hE "ERROR|Exception" "$LOG"/*.log | grep -v "max channels" | sort -u)
if [ -n "$errs" ]; then echo "FAIL errors in logs:"; echo "$errs" | head -20; fail=1; else echo "ok   no errors"; fi
[ $fail = 0 ] && echo PASS || { echo "logs in $LOG"; for f in "$LOG"/*.log; do echo "--- $f"; tail -60 "$f"; done; }
exit $fail
