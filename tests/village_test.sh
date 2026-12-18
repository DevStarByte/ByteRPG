#!/usr/bin/env bash
# Village life self-check (solo, no network): villagers' walks stay clear of houses and props, they're indoors
# before dawn and out where their plan says by mid-morning (weekday, weather), heart events play in order and once,
# small talk mentions what happened yesterday, and the town rating goes up with letters, bunting and the sign.
# Usage: tests/village_test.sh   (needs godot-mono on PATH, or GODOT=path)
set -u
cd "$(dirname "$0")/.."
GODOT=${GODOT:-godot-mono}
LOG=$(mktemp -d)
dotnet build -v q -nologo >/dev/null || { echo "FAIL: build"; exit 1; }
$GODOT --headless --path . -- --solo --no-save --lang en --village-bot --quit-in 40 >"$LOG/v.log" 2>&1

fail=0
check() { if grep -qE "$1" "$LOG/v.log"; then echo "ok   $2"; else echo "FAIL $2"; fail=1; fi; }
check "bot: legs [0-9]+, blocked 0$" "every walk in every schedule is clear of houses and props"
check "bot: out at 4:48 0$" "everyone is indoors before dawn"
check "bot: out at 9:36 9, in: bramble,nimbus$" "by mid-morning everyone is out but Bramble (Monday off) and Nimbus (late riser)"
check "bot: hazel out, 1.[0-9] from pond" "Hazel fishes at the pond"
check "bot: quill out, 1.[0-9] from museum" "Quill is at the collection board"
check "bot: rain nimbus in, iris in" "rain keeps Nimbus and Iris home"
check "bot: marigold out, 1.[0-9] from market" "Saturdays Marigold sells at the market"
check "bot: hazel walks [1-9]" "a villager on her way walks"
check "bot: visit inside True, talk bramble, pieces 7$" "walk into Bramble's house by the door, find them home among their furniture"
check "bot: visit walls hold True" "the room's walls keep you inside"
check "bot: visit left True" "the door mat leads back outside"
check "bot: visit at 4:48 inside False" "before dawn the door is locked"
check "dialog hazel/h2 speaker" "the 2-heart event plays"
check "bot: hearts 4: h2 1, h4 1, h6 0" "the 4-heart event plays after it"
check "dialog hazel/again speaker" "a heart event doesn't repeat"
check "bot: hearts 6: h2 1, h4 1, h6 1" "the 6-heart event plays"
check "scrapbook: Hazel's 6-heart event" "the scrapbook keeps a heart event"
if [ "$(grep -c "scrapbook: Hazel's 4-heart event" "$LOG/v.log")" = 1 ]; then echo "ok   a heart event goes in the scrapbook once"; else echo "FAIL a heart event goes in the scrapbook once"; fail=1; fi
check "small talk hazel: Fishing yesterday" "small talk mentions what happened yesterday"
check "bot: town stars 5, cheer up 1 -> 17 of 17, mail [0-9]+ -> [0-9]+" "a better town gets stars and bunting"
check "town rating: 5 stars" "the new rating is announced"
check "bot: village done" "the bot finished"
if grep -qE "ERROR|Unhandled exception" "$LOG/v.log"; then echo "FAIL errors in the log:"; grep -E "ERROR|Unhandled exception" "$LOG/v.log" | head -5; fail=1; fi
mail=$(grep -oE "mail [0-9]+ -> [0-9]+" "$LOG/v.log" | head -1)
if [ -n "$mail" ] && [ "$(awk '{print $4 - $2}' <<<"$mail")" -gt 0 ]; then echo "ok   the new star brings a letter"; else echo "FAIL no letter for the new star ($mail)"; fail=1; fi
[ $fail = 0 ] && echo PASS || echo "log: $LOG/v.log"
exit $fail
