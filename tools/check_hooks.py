#!/usr/bin/env python3
"""Fail when a live [HarmonyPatch] attribute is outside GameMod/Engine/."""
import pathlib, re, sys

ALLOWED = {
    "Features/MatchmakerLog.cs",
}

root = pathlib.Path(__file__).resolve().parent.parent / "GameMod"
comments = re.compile(r"//[^\n]*|/\*.*?\*/", re.S)
offenders = []
for path in sorted(root.rglob("*.cs")):
    rel = path.relative_to(root).as_posix()
    if rel.startswith("Engine/") or rel in ALLOWED:
        continue
    text = comments.sub("", path.read_text(encoding="utf-8-sig"))
    for number, line in enumerate(text.splitlines(), 1):
        if "[HarmonyPatch" in line:
            offenders.append(f"{rel}: [HarmonyPatch] outside GameMod/Engine/")
            break
if offenders:
    print("\n".join(offenders))
    print("ERROR: Put Harmony patches in GameMod/Engine/<EngineClass>.cs (see WORKSTREAMS.md).")
    sys.exit(1)
