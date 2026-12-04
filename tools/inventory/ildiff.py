#!/usr/bin/env python3
"""Usage: ildiff.py <inventory directory> <method text>"""
import difflib
import pathlib
import sys


def methods(path):
    found, current = {}, None
    for line in path.read_text(encoding="utf-8").splitlines():
        if line.startswith("== "):
            current = found.setdefault(line[3:], [])
        elif current is not None:
            current.append(line)
    return found


def main():
    directory, text = pathlib.Path(sys.argv[1]), sys.argv[2]
    original, transpiled = methods(directory / "original-il.txt"), methods(directory / "transpiled-il.txt")
    names = sorted(name for name in transpiled if text in name)
    if not names:
        print("ERROR: no transpiled method contains: " + text)
        return 1
    for name in names:
        print("== " + name)
        for line in difflib.unified_diff(original.get(name, []), transpiled[name], "original", "transpiled", lineterm="", n=3):
            print(line)
    return 0


if __name__ == "__main__":
    sys.exit(main())
