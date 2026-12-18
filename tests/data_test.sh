#!/usr/bin/env bash
# Data check: every item, villager and level the game tables name exists (recipes, quests, projects, shops,
# makers, animals, fish, bugs, ...), and the calendar, skill levels and a year of shop days follow their rules.
# Usage: tests/data_test.sh   (needs godot-mono on PATH, or GODOT=path)
set -u
cd "$(dirname "$0")/.."
GODOT=${GODOT:-godot-mono}
dotnet build -v q -nologo >/dev/null || { echo "FAIL: build"; exit 1; }
out=$($GODOT --headless --path . -- --check-data 2>&1)
if grep -q "data OK" <<<"$out"; then echo "ok   game tables are consistent"; echo PASS; exit 0; fi
echo "FAIL game tables:"; grep "data" <<<"$out"; exit 1
