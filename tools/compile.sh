#!/usr/bin/env bash
# Checks that the game's C# compiles, without opening Unity (Unity's own compiler and its last reference lists).
# Usage: tools/compile.sh [filter]     prints "0 errors" or the errors (only lines matching the filter, if given)
cd "/e/Code/Game/HazardPay/My project" || exit 1
U="C:/Program Files/Unity/Hub/Editor/6000.5.9f1/Editor/Data/DotNetSdk"
R=Library/Bee/artifacts/1900b0aE.dag
T=$(mktemp -d); W=$(cygpath -m "$T")
list() { find Assets -name '*.cs' "$@" | sed 's/.*/"&"/'; }
grep -v '\.cs"$' $R/Assembly-CSharp.rsp | sed "s|-out:.*|-out:\"$W/game.dll\"|; s|-refout:.*|-refout:\"$W/game.ref.dll\"|" | grep -v 'additionalfile' > "$T/game.rsp"
echo >> "$T/game.rsp"
list -not -path '*/Editor/*' >> "$T/game.rsp"
"$U/dotnet.exe" "$U/sdk/8.0.318/Roslyn/bincore/csc.dll" -noconfig "@$W/game.rsp" > "$T/out.txt" 2>&1
if ! grep -q 'error CS' "$T/out.txt"; then
  grep -v '\.cs"$' $R/Assembly-CSharp-Editor.rsp | sed "s|-out:.*|-out:\"$W/ed.dll\"|; s|-refout:.*|-refout:\"$W/ed.ref.dll\"|; s|-r:.*Assembly-CSharp.ref.dll\"|-r:\"$W/game.ref.dll\"|" | grep -v 'additionalfile' > "$T/ed.rsp"
  echo >> "$T/ed.rsp"
  list -path '*/Editor/*' >> "$T/ed.rsp"
  "$U/dotnet.exe" "$U/sdk/8.0.318/Roslyn/bincore/csc.dll" -noconfig "@$W/ed.rsp" >> "$T/out.txt" 2>&1
fi
N=$(grep -c 'error' "$T/out.txt")
echo "$N errors"
grep 'error' "$T/out.txt" | grep -i "${1:-.}" | sort -u | head -40
rm -rf "$T"
