#!/bin/bash
# Usage: ./run.sh [GameMod.dll] [--il Namespace.Type.Method] > out.txt   (needs OLPATH)
set -e
cd "$(dirname "$0")"
DLL="${1:-../../linux/GameMod.dll}"
mcs -r:../../GameMod/0Harmony.dll -out:patchdump.exe PatchDump.cs TranspilerIL.cs >/dev/null
cp -f ../../GameMod/0Harmony.dll .
mono patchdump.exe "$DLL" "$OLPATH/Overload_Data/Managed" "${@:2}"
