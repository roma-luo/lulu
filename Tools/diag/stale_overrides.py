"""List scene overrides whose target lies inside a prefab's nested FBX instance that no longer resolves.
For each prefab under Assets/Lulu/Prefabs: its current PrefabInstance ids and the FBX-side fileIDs it mentions.
A scene override target {fileID, guid=prefab} is valid if it is a direct object of the prefab or (inst ^ src) & 0x7FFF...
for a current inst and a src mentioned. Otherwise it is reported as stale."""
import os, re, sys, glob, collections
ROOT = sys.argv[1]
M = 0xFFFFFFFFFFFFFFFF
prefabs = {}
for meta in glob.glob(os.path.join(ROOT, 'Assets', 'Lulu', 'Prefabs', '**', '*.prefab.meta'), recursive=True):
    g = re.search(r'guid: (\w+)', open(meta, encoding='utf-8').read()).group(1)
    path = meta[:-5]
    if len(sys.argv) > 2:
        import subprocess
        rel = os.path.relpath(path, ROOT).replace('\\', '/')
        try: txt = subprocess.run(['git', '-C', ROOT, 'show', sys.argv[2] + ':' + rel], capture_output=True, text=True, encoding='utf-8', check=True).stdout
        except Exception: continue
    else:
        txt = open(path, encoding='utf-8').read()
    direct = set(int(x) for x in re.findall(r'^--- !u!\d+ &(-?\d+)', txt, re.M))
    insts = set(int(x) for x in re.findall(r'^--- !u!1001 &(-?\d+)', txt, re.M))
    srcs = set(int(x) for x in re.findall(r'(?:target|m_CorrespondingSourceObject): \{fileID: (-?\d+), guid: \w+', txt))
    valid = set(direct)
    for i in insts:
        for s in srcs:
            valid.add(((i & M) ^ (s & M)) & 0x7FFFFFFFFFFFFFFF)
    prefabs[g] = (os.path.basename(path), valid)
for scene in sorted(glob.glob(os.path.join(ROOT, 'Assets', 'Lulu', 'Scenes', '*.unity'))):
    txt = open(scene, encoding='utf-8').read()
    stale = collections.Counter(); mat_stale = collections.Counter(); total = collections.Counter()
    for m in re.finditer(r'- target: \{fileID: (-?\d+), guid: (\w+), type: 3\}\n\s+propertyPath: (.+)', txt):
        fid, g, prop = int(m.group(1)), m.group(2), m.group(3)
        if g not in prefabs: continue
        name, valid = prefabs[g]
        total[name] += 1
        if fid not in valid:
            stale[name] += 1
            if 'm_Materials' in prop: mat_stale[name] += 1
    if stale:
        print(os.path.basename(scene))
        for n in sorted(stale): print(f'   {n}: {stale[n]} of {total[n]} overrides stale ({mat_stale[n]} of them materials)')
