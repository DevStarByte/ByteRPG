#!/usr/bin/env bash
# Sound check: every built-in sound renders without silence or clicks, every instrument and level has a sound,
# and every sound name the code plays exists. Prints each sound's length and loudness.
# Usage: tests/sound_test.sh [dir]   (dir: also save every sound there as a .wav to listen to; needs godot-mono, or GODOT=path)
set -u
cd "$(dirname "$0")/.."
GODOT=${GODOT:-godot-mono}
dotnet build -v q -nologo >/dev/null || { echo "FAIL: build"; exit 1; }
[ $# -gt 0 ] && mkdir -p "$1"
out=$($GODOT --headless --path . -- --check-sounds ${1:+"$(realpath "$1")"} 2>&1)
grep -E "^sound (sfx|loop|song|note)" <<<"$out"
grep -q "sounds OK" <<<"$out" || { echo "FAIL sounds:"; grep "^sound:" <<<"$out"; exit 1; }
echo "ok   every sound renders cleanly"
# names written in the code on lines that play a sound; "coin", "plant" and "water" there are items and farm actions
known=$(grep -oE "^sound (sfx|loop|song) +[a-z_]+" <<<"$out" | awk '{print $3}')
missing=()
for n in $(grep -rhE 'Audio\.(Play|PlayAt|Bed|LoopAt|Music)\(' scripts --include=*.cs | grep -v '^\s*///' | grep -oE '"[a-z_]+"' | tr -d '"' | sort -u); do
  case " coin plant water " in *" $n "*) continue ;; esac
  grep -qx "$n" <<<"$known" || [ -f "assets/audio/sfx/$n.ogg" ] || [ -f "assets/audio/music/$n.ogg" ] || missing+=("$n")
done
[ ${#missing[@]} = 0 ] || { echo "FAIL the code plays sounds that don't exist: ${missing[*]}"; exit 1; }
echo "ok   every sound the code plays exists"
echo PASS
