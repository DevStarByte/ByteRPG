#!/usr/bin/env bash
# Farmhand saves: a friend's character lives in the host's world. Session 1: Mochi joins and leaves.
# Session 2: Mochi joins again with a different look and gets the character the world kept.
# Saves go to temp folders (XDG_DATA_HOME), never your real ones. Needs godot-mono and UDP port 7777 free.
set -u
cd "$(dirname "$0")/.."
GODOT=${GODOT:-godot-mono}
LOG=$(mktemp -d)
dotnet build -v q -nologo >/dev/null || { echo "FAIL: build"; exit 1; }

session() { # $1 = session number, $2 = Mochi's species
  XDG_DATA_HOME="$LOG/host-data" $GODOT --headless --path . -- --lang en --host --name Farmy --quit-in 12 >"$LOG/host$1.log" 2>&1 &
  sleep 2
  XDG_DATA_HOME="$LOG/friend-data" $GODOT --headless --path . -- --lang en --join 127.0.0.1 --name Mochi --species $2 --quit-in 8 >"$LOG/c$1.log" 2>&1 &
  wait
}
session 1 1
session 2 3

fail=0
check() { if grep -qE "$2" "$LOG/$1"; then echo "ok   $1: $3"; else echo "FAIL $1: $3"; fail=1; fi; }
check host1.log "joined: Mochi" "Mochi joins the first time"
world=$(find "$LOG/host-data" -name world.json | head -1)
if [ -n "$world" ] && grep -q '"name:mochi"' "$world"; then echo "ok   world.json keeps Mochi's character"; else echo "FAIL world.json has no farmhand Mochi"; fail=1; fi
check host2.log "farmhand back: Mochi \(name:mochi\)" "Mochi gets the kept character back"
if find "$LOG/friend-data" -name character.json | grep -q .; then echo "FAIL the friend's own save was written"; fail=1; else echo "ok   the friend's own save is untouched"; fi
if grep -hE "ERROR|Unhandled exception" "$LOG"/*.log | grep -v "Unable to send packet on channel 0, max channels: 0"; then echo "FAIL: errors in logs ($LOG)"; fail=1; fi
[ $fail = 0 ] && echo "PASS" || echo "logs in $LOG"
exit $fail
