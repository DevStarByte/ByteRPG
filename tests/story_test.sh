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
# Villager routines: a bad place, token or home in a schedule must be caught.
bad=$(mktemp --suffix=.json)
sed 's/"7 museum"/"7 nowhere"/; s/"weekend"/"weekendz"/; s/"House6"/"House99"/' data/story/slice.json >"$bad"
out=$($GODOT --headless --path . -- --check-story "$bad" 2>&1)
rm -f "$bad"
for expect in "place 'nowhere' is not a marker" "unknown schedule token 'weekendz'" "home 'House99' is not a house"; do
  if grep -qF "$expect" <<<"$out"; then echo "ok   broken routine caught: $expect"; else echo "FAIL broken routine not caught: $expect"; fail=1; fi
done
# Snowball Eve: each var set must give exactly this ending (the first matching entry wins, so overlaps test priority).
eve="season=3,festival_plan=3,crystal_choice=1,spring_focus=2"
friends="hearts_mira=8,hearts_barnaby=8,hearts_pip=8,hearts_willow=8,museum_count=15"
cases=(
  "$eve|quiet_hearth"
  "$eve,crystal_choice=4,$friends|crowned_neighbor"
  "$eve,crystal_choice=4,$friends,festival_plan=1,spring_focus=1|crowned_neighbor"
  "$eve,crystal_choice=4,$friends,hearts_pip=7|meadow_watch"
  "$eve,crystal_choice=4,$friends,museum_count=14|meadow_watch"
  "$eve,crystal_choice=1,$friends|meadow_watch"
  "$eve,crystal_choice=2|golden_harvest"
  "$eve,spring_focus=1,hearts_mira=6|golden_harvest"
  "$eve,spring_focus=1,hearts_mira=5|quiet_hearth"
  "$eve,crystal_choice=2,festival_plan=1|golden_harvest"
  "$eve,festival_plan=1|meadow_watch"
  "$eve,hearts_barnaby=6|meadow_watch"
  "$eve,festival_plan=1,spring_focus=3|meadow_watch"
  "$eve,festival_plan=2|cozy_cafe"
  "$eve,spring_focus=3|cozy_cafe"
  "$eve,hearts_willow=6|cozy_cafe"
  "$eve,season=2|none"
  "$eve,crystal_choice=0|none"
  "$eve,finale_done=1|none"
)
sets=$(printf '%s;' "${cases[@]%%|*}")
for run in 1 2; do # twice: the same vars must give the same ending
  out=$($GODOT --headless --path . -- --story-ending "${sets%;}" 2>&1)
  for c in "${cases[@]}"; do
    if grep -qF "story ending [${c%%|*}]: ${c##*|}" <<<"$out"; then [ $run = 1 ] && echo "ok   ending ${c##*|} for ${c%%|*}"
    else echo "FAIL run $run: expected ${c##*|} for ${c%%|*}"; grep -F "[${c%%|*}]" <<<"$out"; fail=1; fi
  done
done
for e in golden_harvest meadow_watch cozy_cafe quiet_hearth crowned_neighbor; do
  printf '%s\n' "${cases[@]}" | grep -q "|$e$" || { echo "FAIL no case reaches $e"; fail=1; }
done
[ $fail = 0 ] && echo PASS
exit $fail
