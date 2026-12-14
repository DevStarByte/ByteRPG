#!/usr/bin/env bash
# Story check: the real story must validate cleanly, and a deliberately broken one must be caught.
set -u
cd "$(dirname "$0")/.."
GODOT=${GODOT:-godot-mono}
dotnet build -v q -nologo >/dev/null || { echo "FAIL: build"; exit 1; }
fail=0
out=$($GODOT --headless --path . -- --check-story 2>&1)
if grep -q "story OK" <<<"$out"; then echo "ok   data/story/slice.json is valid"; else echo "FAIL data/story/slice.json:"; grep "story" <<<"$out"; fail=1; fi
out=$($GODOT --headless --path . -- --check-story res://tests/fixtures/broken_story.json 2>&1)
for expect in "missing node 'nowhere'" "hidden: can never be reached" "ending 'lost': no choice leads to it" "reads 'typo_var' but nothing ever sets it"; do
  if grep -qF "$expect" <<<"$out"; then echo "ok   broken story caught: $expect"; else echo "FAIL broken story not caught: $expect"; fail=1; fi
done
[ $fail = 0 ] && echo PASS
exit $fail
