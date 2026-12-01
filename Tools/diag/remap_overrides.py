"""Re-point scene overrides orphaned when Lulu/Art/Sync re-made each prefab's "Model" child (new PrefabInstance id).
usage: python remap_overrides.py <unity project root> <git rev with the old prefabs, e.g. dbbb312~1> [--yes]
For each prefab under Assets/Lulu/Prefabs whose single nested PrefabInstance id changed between <rev> and the working tree,
a scene override target (old_inst ^ src) & 0x7FFF... becomes (new_inst ^ src) & 0x7FFF... (Unity's id for an object of a
nested prefab instance). Without --yes it only counts. Scenes are written with \n kept as they are."""
import os, re, sys, glob, subprocess, collections
ROOT, REV = sys.argv[1], sys.argv[2]
WRITE = '--yes' in sys.argv
M, LOW = 0xFFFFFFFFFFFFFFFF, 0x7FFFFFFFFFFFFFFF
def insts(txt): return [int(x) for x in re.findall(r'^--- !u!1001 &(-?\d+)', txt, re.M)]
def srcs(txt): return set(int(x) for x in re.findall(r'(?:target|m_CorrespondingSourceObject): \{fileID: (-?\d+), guid: \w+', txt))
remap = {}   # guid -> {old composite: new composite}
for meta in glob.glob(os.path.join(ROOT, 'Assets', 'Lulu', 'Prefabs', '**', '*.prefab.meta'), recursive=True):
    g = re.search(r'guid: (\w+)', open(meta, encoding='utf-8').read()).group(1)
    path = meta[:-5]
    rel = os.path.relpath(path, ROOT).replace('\\', '/')
    new = open(path, encoding='utf-8').read()
    r = subprocess.run(['git', '-C', ROOT, 'show', REV + ':' + rel], capture_output=True, text=True, encoding='utf-8')
    if r.returncode != 0: continue
    old = r.stdout
    oi, ni = insts(old), insts(new)
    if len(oi) != 1 or len(ni) != 1 or oi[0] == ni[0]: continue
    table = {}
    for s in srcs(old) | srcs(new):
        table[((oi[0] & M) ^ (s & M)) & LOW] = ((ni[0] & M) ^ (s & M)) & LOW
    remap[g] = table
pat = re.compile(r'(\{fileID: )(-?\d+)(, guid: )(\w+)(, type: 3\})')
for scene in sorted(glob.glob(os.path.join(ROOT, 'Assets', 'Lulu', 'Scenes', '*.unity'))):
    with open(scene, encoding='utf-8', newline='') as f: txt = f.read()
    n = collections.Counter()
    def sub(m):
        g, fid = m.group(4), int(m.group(2))
        t = remap.get(g)
        if t and fid in t:
            n[g] += 1
            return m.group(1) + str(t[fid]) + m.group(3) + g + m.group(5)
        return m.group(0)
    out = pat.sub(sub, txt)
    if n:
        print(f'{os.path.basename(scene)}: {sum(n.values())} references re-pointed')
        if WRITE:
            with open(scene, 'w', encoding='utf-8', newline='') as f: f.write(out)
print('written' if WRITE else 'dry run (add --yes to write)')
