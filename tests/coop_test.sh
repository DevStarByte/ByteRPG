#!/usr/bin/env bash
# Headless co-op self-check: a host and two bot clients join, see each other, chat, and fight slimes.
# Usage: tests/coop_test.sh   (needs godot-mono on PATH and a free UDP port (random, or PORT=n))
set -u
cd "$(dirname "$0")/.."
PORT=${PORT:-$((20000 + RANDOM % 20000))}
GODOT=${GODOT:-godot-mono}
LOG=$(mktemp -d)
dotnet build -v q -nologo >/dev/null || { echo "FAIL: build"; exit 1; }

$GODOT --headless --path . -- --no-save --lang en --port $PORT --host --easy-pets --name Hosty --class 0 --fight --say "hello from host" --say-at 6 --quit-in 22 >"$LOG/host.log" 2>&1 &
sleep 2
$GODOT --headless --path . -- --no-save --lang en --port $PORT --join 127.0.0.1 --name Mochi --species 1 --class 1 --fight --say "hi from mochi" --quit-in 20 >"$LOG/c1.log" 2>&1 &
$GODOT --headless --path . -- --no-save --lang en --port $PORT --join 127.0.0.1 --name Pip --species 2 --class 3 --fight --quit-in 20 >"$LOG/c2.log" 2>&1 &
wait

fail=0
check() { if grep -qE "$2" "$LOG/$1"; then echo "ok   $1: $3"; else echo "FAIL $1: $3"; fail=1; fi; }
for f in host.log c1.log c2.log; do
  check $f "roster: .*Hosty.*Mochi.*Pip|roster: .*Hosty.*Pip.*Mochi" "sees all three players"
  check $f "chat Hosty: hello from host" "got host's chat"
  check $f "chat Mochi: hi from mochi" "got client's chat"
done
check host.log "popped slime" "slimes get popped"
check host.log "picked up" "loot drops get picked up"
check c1.log "level up: (Hosty|Mochi|Pip) -> 2" "shared XP levels someone up (seen by a client)"
check host.log "pet befriended: slime pet 2 by" "popping slimes befriends a mini slime (--easy-pets)"
check c2.log "look: (Hosty|Mochi|Pip) pet 2" "a client sees a player's new mini slime"
# ignored: ENet's 'max channels: 0' when several bots quit at the same moment (#41), nothing is lost
if grep -hE "ERROR|Unhandled exception" "$LOG"/*.log | grep -v "Unable to send packet on channel 0, max channels: 0"; then echo "FAIL: errors in logs ($LOG)"; fail=1; fi
[ $fail = 0 ] && echo "PASS" || echo "logs in $LOG"
exit $fail
