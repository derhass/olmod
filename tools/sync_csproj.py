#!/usr/bin/env python3
"""Rewrite the <Compile Include> block of GameMod.csproj from the .cs files on disk."""
import pathlib

root = pathlib.Path(__file__).resolve().parent.parent / "GameMod"
csproj = root / "GameMod.csproj"
data = csproj.read_bytes()
bom = data.startswith(b"\xef\xbb\xbf")
lines = data.decode("utf-8-sig").split("\r\n")
block = [i for i, line in enumerate(lines) if "<Compile Include=" in line]
if block != list(range(block[0], block[-1] + 1)):
    raise SystemExit("ERROR: Compile entries in GameMod.csproj are not one block.")
indent = lines[block[0]][: len(lines[block[0]]) - len(lines[block[0]].lstrip())]
sources = sorted(str(p.relative_to(root)).replace("/", "\\") for p in root.rglob("*.cs"))
entries = [f'{indent}<Compile Include="{s}" />' for s in sources]
lines[block[0] : block[-1] + 1] = entries
csproj.write_bytes((b"\xef\xbb\xbf" if bom else b"") + "\r\n".join(lines).encode("utf-8"))
print(f"{len(entries)} Compile entries (was {len(block)})")
