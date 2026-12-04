#!/usr/bin/env python3
"""Usage: compare.py <base inventory> <changed inventory> [accepted.txt]"""
import collections
import difflib
import pathlib
import re
import sys

OLMOD_MEMBER = re.compile(r"GameMod\.[\w.+`<>$]*::")
LIST_FILES = ["console-commands.txt", "cli-flags.txt", "pref-keys.txt", "message-types.txt", "offline-failures.txt"]


def read_lines(directory, name):
    return (directory / name).read_text(encoding="utf-8").splitlines()


def patch_groups(lines):
    groups = collections.OrderedDict()
    for line in lines:
        target, kind, name, priority = line.split(" | ")
        groups.setdefault((target, kind), []).append((name.rsplit(".", 1)[0], priority))
    return groups


def exact_names(base_class):
    parts = base_class.split("+")
    return {base_class, "_".join(parts), parts[0] + "_" + parts[-1], parts[-1]}


def pair_classes(base, changed):
    pairs = {}
    free = set(range(len(changed)))
    for match in (lambda b, c: c in exact_names(b), lambda b, c: c.endswith("_" + b.split("+")[-1])):
        for i, (base_class, _) in enumerate(base):
            if i in pairs:
                continue
            for j in sorted(free):
                if match(base_class, changed[j][0]):
                    pairs[i] = j
                    free.discard(j)
                    break
    return pairs


def compare_patches(base_dir, changed_dir, report, renames):
    base = patch_groups(read_lines(base_dir, "patches.txt"))
    changed = patch_groups(read_lines(changed_dir, "patches.txt"))
    for key in sorted(set(base) | set(changed)):
        target, kind = key
        old, new = base.get(key, []), changed.get(key, [])
        pairs = pair_classes(old, new)
        for i, (name, _) in enumerate(old):
            if i not in pairs:
                report.append(("patch missing: %s | %s | %s" % (target, kind, name), []))
        for j, (name, _) in enumerate(new):
            if j not in pairs.values():
                report.append(("patch added: %s | %s | %s" % (target, kind, name), []))
        for i, j in sorted(pairs.items()):
            if old[i][0] != new[j][0]:
                renames.append("%s | %s | %s -> %s" % (target, kind, old[i][0], new[j][0]))
            if old[i][1] != new[j][1]:
                report.append(("patch priority: %s | %s | %s %s -> %s" % (target, kind, old[i][0], old[i][1], new[j][1]), []))
        changed_order = [i for j in range(len(new)) for i, paired in pairs.items() if paired == j]
        if changed_order != sorted(changed_order):
            detail = ["base:    " + ", ".join(old[i][0] for i in sorted(pairs)),
                      "changed: " + ", ".join(old[i][0] for i in changed_order)]
            report.append(("patch order: %s | %s" % (target, kind), detail))


def check_overrides(changed_dir, report):
    groups = patch_groups(read_lines(changed_dir, "patches.txt"))
    for (target, kind), patches in groups.items():
        if kind != "Prefix":
            continue
        for index, (name, priority) in enumerate(patches):
            if not name.endswith("_Override"):
                continue
            if index != len(patches) - 1 or priority != "p0":
                report.append(("override not the last prefix: %s | %s %s" % (target, name, priority), []))
            for transpiler, _ in groups.get((target, "Transpiler"), []):
                report.append(("override has a dead transpiler: %s | %s" % (target, transpiler), []))


def il_methods(directory):
    methods = collections.OrderedDict()
    current = None
    for line in read_lines(directory, "transpiled-il.txt"):
        if line.startswith("== "):
            current = methods.setdefault(line[3:], [])
        else:
            current.append(OLMOD_MEMBER.sub("GameMod::", line))
    return methods


def compare_il(base_dir, changed_dir, report):
    base, changed = il_methods(base_dir), il_methods(changed_dir)
    for method in sorted(set(base) | set(changed)):
        if method not in changed:
            report.append(("il only in base: " + method, []))
        elif method not in base:
            report.append(("il only in changed: " + method, []))
        elif base[method] != changed[method]:
            diff = difflib.unified_diff(base[method], changed[method], lineterm="", n=2)
            report.append(("il differs: " + method, list(diff)[2:]))


def compare_handlers(base_dir, changed_dir, report, renames):
    def by_message(directory):
        handlers = collections.defaultdict(list)
        for line in read_lines(directory, "message-handlers.txt"):
            registration, handler = line.split(" -> ")
            handlers[registration].append(handler)
        return handlers
    base, changed = by_message(base_dir), by_message(changed_dir)
    for registration in sorted(set(base) | set(changed)):
        old, new = base.get(registration, []), changed.get(registration, [])
        if len(old) != len(new):
            report.append(("message handler count: %s %d -> %d" % (registration, len(old), len(new)), []))
        elif old != new:
            renames.append("%s -> %s became %s" % (registration, ", ".join(old), ", ".join(new)))


def compare_lists(base_dir, changed_dir, report):
    for name in LIST_FILES:
        old = collections.Counter(read_lines(base_dir, name))
        new = collections.Counter(read_lines(changed_dir, name))
        for line in sorted((old - new).elements()):
            report.append(("%s only in base: %s" % (name, line), []))
        for line in sorted((new - old).elements()):
            report.append(("%s only in changed: %s" % (name, line), []))


def count_literal_changes(base_dir, changed_dir):
    old = collections.Counter(read_lines(base_dir, "string-literals.txt"))
    new = collections.Counter(read_lines(changed_dir, "string-literals.txt"))
    return sum(((old - new) + (new - old)).values())


def read_accepted(path):
    if path is None:
        return set()
    lines = (line.split("#", 1)[0].strip() for line in path.read_text(encoding="utf-8").splitlines())
    return {line for line in lines if line}


def main():
    base_dir, changed_dir = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    accepted = read_accepted(pathlib.Path(sys.argv[3]) if len(sys.argv) > 3 else None)
    report, renames = [], []
    compare_patches(base_dir, changed_dir, report, renames)
    check_overrides(changed_dir, report)
    compare_il(base_dir, changed_dir, report)
    compare_handlers(base_dir, changed_dir, report, renames)
    compare_lists(base_dir, changed_dir, report)
    literal_changes = count_literal_changes(base_dir, changed_dir)

    (changed_dir.parent / "renames.txt").write_text("\n".join(renames) + "\n", encoding="utf-8")
    unaccepted = [(key, detail) for key, detail in report if key not in accepted]
    for key, detail in unaccepted:
        print(key)
        for line in detail:
            print("    " + line)
    unused = accepted - {key for key, _ in report}
    for key in sorted(unused):
        print("accepted but not seen: " + key)
    print("%d differences, %d accepted, %d to review; %d renames in %s" % (
        len(report), len(report) - len(unaccepted), len(unaccepted), len(renames), changed_dir.parent / "renames.txt"))
    print("%d string literal changes, not checked: diff the two string-literals.txt to read them" % literal_changes)
    return 1 if unaccepted else 0


if __name__ == "__main__":
    sys.exit(main())
