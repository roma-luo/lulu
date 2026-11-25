"""Compare the GameObject names in a Unity scene between HEAD and the working tree (one-off check, 2026-11-25).

python Tools/diag/scene_name_counts.py Assets/Lulu/Scenes/30_River.unity
Prints every name whose count changed: name, HEAD count, now count.
"""
import collections
import re
import subprocess
import sys

path = sys.argv[1]
root = subprocess.run(["git", "rev-parse", "--show-toplevel"], capture_output=True, text=True).stdout.strip()
head = subprocess.run(["git", "-C", root, "show", "HEAD:" + path], capture_output=True, text=True, encoding="utf-8").stdout
with open(f"{root}/{path}", encoding="utf-8") as f:
    now = f.read()
rx = re.compile(r"^  m_Name: (.*)$", re.M)
a = collections.Counter(rx.findall(head))
b = collections.Counter(rx.findall(now))
for name in sorted(set(a) | set(b)):
    if a[name] != b[name]:
        print(f"{name!r}: {a[name]} -> {b[name]}")
# prefab instances, by source prefab (named from its .meta guid where it can be found)
gx = re.compile(r"m_SourcePrefab: \{fileID: \d+, guid: ([0-9a-f]+)")
pa, pb = collections.Counter(gx.findall(head)), collections.Counter(gx.findall(now))
names = {}
import glob, os
for meta in glob.glob(f"{root}/Assets/**/*.prefab.meta", recursive=True) + glob.glob(f"{root}/Assets/**/*.fbx.meta", recursive=True):
    with open(meta, encoding="utf-8", errors="ignore") as f:
        m = re.search(r"guid: ([0-9a-f]+)", f.read())
    if m: names[m.group(1)] = os.path.basename(meta)[:-5]
for g in sorted(set(pa) | set(pb), key=lambda g: names.get(g, g)):
    if pa[g] != pb[g]:
        print(f"prefab {names.get(g, g)}: {pa[g]} -> {pb[g]}")
