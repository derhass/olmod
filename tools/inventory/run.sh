#!/bin/bash
# Usage: ./run.sh <GameMod.dll> <output directory>   (needs OLPATH)
set -e
cd "$(dirname "$0")"
mcs -r:../../GameMod/0Harmony.dll -out:inventory.exe Inventory.cs OfflineHarmony.cs CallScan.cs IlReader.cs >/dev/null
cp -f ../../GameMod/0Harmony.dll .
mkdir -p "$2"
mono inventory.exe "$1" "$OLPATH/Overload_Data/Managed" "$2" >"$2/mono.log" 2>&1 || { cat "$2/mono.log"; exit 1; }
grep "^inventory:" "$2/mono.log"
