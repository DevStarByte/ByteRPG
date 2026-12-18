#!/usr/bin/env bash
# Together self-check: a host and a joining bot write letters with a gift, play the flute as a band, set off a
# firework, roast a marshmallow at a campfire and share it on a picnic blanket; a solo bot claims and furnishes a
# house, and a villager visits it, comments, and writes a thank-you letter.
# Usage: tests/together_test.sh   (needs godot-mono on PATH, or GODOT=path, and a free UDP port (random, or PORT=n))
set -u
cd "$(dirname "$0")/.."
PORT=${PORT:-$((20000 + RANDOM % 20000))}
GODOT=${GODOT:-godot-mono}
LOG=$(mktemp -d)
dotnet build -v q -nologo >/dev/null || { echo "FAIL: build"; exit 1; }

$GODOT --headless --path . -- --no-save --lang en --port $PORT --host --name Cozy --together-bot --quit-in 30 >"$LOG/host.log" 2>&1 &
sleep 2
$GODOT --headless --path . -- --no-save --lang en --port $PORT --join 127.0.0.1 --name Friend --together-bot --quit-in 28 >"$LOG/c1.log" 2>&1 &
$GODOT --headless --path . -- --no-save --lang en --port $((PORT + 1)) --solo --name Homey --visit-bot --quit-in 30 >"$LOG/visit.log" 2>&1 &
wait

fail=0
check() { if grep -qE "$2" "$LOG/$1"; then echo "ok   $1: $3"; else echo "FAIL $1: $3"; fail=1; fi; }
check host.log "letter from Cozy to Friend: player2, gift berry" "posts a letter with a present"
check host.log "bot: berries after posting 0" "the present leaves the sender's bag"
check c1.log "bot client: letter gift berry 1" "the friend takes the letter and gets the present"
check host.log "band: (Cozy, Friend|Friend, Cozy)" "two friends playing together are a band"
check host.log "firework by Cozy" "sets off a firework outdoors"
check host.log "roasted a marshmallow: Cozy" "roasts a marshmallow at a placed campfire"
check host.log "bot: toasted 1" "gets a toasted marshmallow"
check c1.log "bot client: on the blanket" "the friend sits down on the picnic blanket"
check host.log "picnic: Cozy shared toasted_marshmallow with 1" "food eaten on the blanket is shared"
check visit.log "bot: house pieces 6" "furnishes a house"
check visit.log "visit: mira to house [0-9]+ \(Homey\)" "a villager with hearts picks the house to visit"
check visit.log "visit comment: " "the visitor comments on the house"
check visit.log "bot: visitor away from town True" "the visitor is away from town that afternoon"
check visit.log "visit thanks: mira to Homey, 6 pieces" "the next morning brings a thank-you"
check visit.log "bot: mail [1-9]" "the thank-you letter is in the mailbox"
errs=$(grep -hE "ERROR|Exception" "$LOG"/*.log | grep -v "max channels" | sort -u)
if [ -n "$errs" ]; then echo "FAIL errors in logs:"; echo "$errs" | head -20; fail=1; else echo "ok   no errors"; fi
[ $fail = 0 ] && echo PASS || { echo "logs in $LOG"; for f in "$LOG"/*.log; do echo "--- $f"; tail -40 "$f"; done; }
exit $fail
