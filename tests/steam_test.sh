#!/usr/bin/env bash
# Steam co-op self-check without Steam: --fake-steam swaps Steam's relay network for UDP on this machine, so
# the Steam path (RelayPeer: hello/welcome, relayed RPCs, pings, leaving) runs for real. A host and two bots
# join, see each other, chat and fight; Pip quits early and the others must notice. Then a host vanishes
# and its client must notice too. Finally a joiner walks into a portal, which must work over the relay.
# Usage: tests/steam_test.sh   (needs a free UDP port: random, or PORT=n)
set -u
cd "$(dirname "$0")/.."
PORT=${PORT:-$((20000 + RANDOM % 20000))}
GODOT=${GODOT:-godot-mono}
LOG=$(mktemp -d)
dotnet build -v q -nologo >/dev/null || { echo "FAIL: build"; exit 1; }

$GODOT --headless --path . -- --no-save --lang en --fake-steam $PORT --steam-host --name Hosty --fight --say "hello from host" --say-at 6 --quit-in 30 >"$LOG/host.log" 2>&1 &
sleep 2
$GODOT --headless --path . -- --no-save --lang en --fake-steam --steam-join $PORT --name Mochi --species 1 --fight --say "hi from mochi" --quit-in 26 >"$LOG/c1.log" 2>&1 &
$GODOT --headless --path . -- --no-save --lang en --fake-steam --steam-join $PORT --name Pip --species 2 --fight --quit-in 12 >"$LOG/c2.log" 2>&1 &
wait
# the host vanishes (window closed, no goodbye): the client must notice within the timeout and go back to the menu
$GODOT --headless --path . -- --no-save --lang en --fake-steam $PORT --steam-host --name Gone --quit-in 8 >"$LOG/host2.log" 2>&1 &
sleep 2
$GODOT --headless --path . -- --no-save --lang en --fake-steam --steam-join $PORT --name Left --quit-in 26 >"$LOG/c3.log" 2>&1 &
wait
# a joiner walks into the farm portal: it must travel itself and tell the host, over the Steam relay
PORT2=$((PORT + 1))
$GODOT --headless --path . -- --no-save --lang en --fake-steam $PORT2 --steam-host --name PortalHost --quit-in 14 >"$LOG/phost.log" 2>&1 &
sleep 2
$GODOT --headless --path . -- --no-save --lang en --fake-steam --steam-join $PORT2 --name PortalGuest --at 0,43 --at-time 2 --quit-in 12 >"$LOG/pguest.log" 2>&1 &
wait

fail=0
check() { if grep -qE "$2" "$LOG/$1"; then echo "ok   $1: $3"; else echo "FAIL $1: $3"; fail=1; fi; }
for f in host.log c1.log c2.log; do
  check $f "roster: .*Hosty.*Mochi.*Pip|roster: .*Hosty.*Pip.*Mochi" "sees all three players"
  check $f "chat Hosty: hello from host" "got host's chat"
  check $f "chat Mochi: hi from mochi" "got client's chat (relayed by the host)"
done
check host.log "popped slime" "slimes get popped"
check host.log "picked up" "loot drops get picked up"
check host.log "roster: (Hosty, Mochi|Mochi, Hosty)\s*$" "notices Pip left"
check c1.log "roster: (Hosty, Mochi|Mochi, Hosty)\s*$" "Mochi hears Pip left"
check c3.log "menu: The host left the game" "a client notices the host is gone"
check pguest.log "level: res://scenes/levels/Farm.tscn" "a joined player goes through a portal"
check phost.log "level loaded: res://scenes/levels/Farm.tscn" "the host follows the joiner's level"
if grep -hE "ERROR|Unhandled exception" "$LOG"/*.log; then echo "FAIL: errors in logs ($LOG)"; fail=1; fi
[ $fail = 0 ] && echo "PASS" || echo "logs in $LOG"
exit $fail
