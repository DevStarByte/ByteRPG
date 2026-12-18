#!/usr/bin/env bash
# Runs every self-check in tests/ (fast ones first) and lists what failed. Usage: tests/run_all.sh [name ...]
#   e.g. tests/run_all.sh farm life   (needs godot-mono on PATH, or GODOT=path)
cd "$(dirname "$0")"
tests=("$@"); [ $# = 0 ] && tests=(data lang sound story village coop steam life cozy together farm farmhand)
failed=()
for t in "${tests[@]}"; do
  echo "== $t"
  bash "${t%_test.sh}_test.sh" || failed+=("$t")
done
[ ${#failed[@]} = 0 ] && { echo "ALL PASS (${#tests[@]})"; exit 0; }
echo "FAILED: ${failed[*]}"; exit 1
