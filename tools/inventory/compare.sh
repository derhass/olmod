#!/bin/bash
# Usage: ./compare.sh <base-ref> [<ref>]   (needs OLPATH; without <ref> the working tree is compared)
# Exit status: 0 = no unaccepted differences, 1 = differences to review, 2 = a build failed.
set -e
tools="$(cd "$(dirname "$0")" && pwd)"
repo="$(git -C "$tools" rev-parse --show-toplevel)"
work="$(mktemp -d "${TMPDIR:-/tmp}/olmod-inventory.XXXXXX")"

checkout() {
    mkdir -p "$work/$2"
    if [ -z "$1" ]; then
        (cd "$repo" && git ls-files -co --exclude-standard -z | xargs -0 -I{} sh -c '[ -e "$1" ] && printf "%s\0" "$1"' _ {} | xargs -0 tar -c) | tar -x -C "$work/$2"
    else
        git -C "$repo" archive "$1" | tar -x -C "$work/$2"
    fi
}

inventory() {
    (cd "$work/$1/linux" && ./mono_build.sh >"$work/$1.build.log" 2>&1) || { echo "ERROR: build of $1 failed, see $work/$1.build.log"; exit 2; }
    "$tools/run.sh" "$work/$1/linux/GameMod.dll" "$work/$1.inventory" || { echo "ERROR: inventory of $1 failed"; exit 2; }
}

checkout "$1" base
checkout "$2" changed
inventory base
inventory changed

accepted="$tools/accepted.txt"
[ -f "$accepted" ] || accepted=""
echo "Inventories: $work"
python3 "$tools/compare.py" "$work/base.inventory" "$work/changed.inventory" $accepted
