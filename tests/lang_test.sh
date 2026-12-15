#!/usr/bin/env bash
# Translation check: every language in Resources/ has every English string (same {n} placeholders), every item
# name and every story line, and German text really loads inside Godot.
set -u
cd "$(dirname "$0")/.."
GODOT=${GODOT:-godot-mono}
dotnet build -v q -nologo >/dev/null || { echo "FAIL: build"; exit 1; }
out=$($GODOT --headless --path . -- --check-lang 2>&1)
fail=0
if grep -q "lang OK" <<<"$out"; then echo "ok   every language has every string"; else echo "FAIL translations:"; grep "lang" <<<"$out"; fail=1; fi
if grep -qF "Melonensamen für 80 Münzen gekauft" <<<"$out"; then echo "ok   German text loads"; else echo "FAIL German text did not load"; grep "lang sample" <<<"$out"; fail=1; fi
if grep -qF "Melone wächst nur im Sommer. / Ann und Bo sind jetzt ein Paar~" <<<"$out"; then echo "ok   host messages show in the player's language"; else echo "FAIL host message not translated"; grep "lang message" <<<"$out"; fail=1; fi
[ $fail = 0 ] && echo PASS
exit $fail
