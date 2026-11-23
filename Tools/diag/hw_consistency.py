"""Does this machine compute the same thing twice? A check for flaky memory or CPU, in the way git got hurt.

    python Tools/hw_consistency.py [--seconds 90] [--procs 8] [--mb 192]

The corrupt git objects (Logs/git_corrupt/, Tools/git_corrupt_diff.py) were valid-looking deflate streams with a
few wrong back-references: the right input went into zlib and a wrong stream came out, once in a while. So each
worker here does the same job over and over: it holds a block of scene-like text in memory, and repeatedly
deflates it and hashes it, comparing with the first result. Any difference is the machine computing wrongly
(memory, CPU, heat or power), because the program and the input have not changed. It also compresses the real
scene files the way git does.

Reports the number of rounds and every mismatch. Writes nothing but its output.
"""
import argparse
import hashlib
import multiprocessing as mp
import pathlib
import random
import time
import zlib


def block(seed, mb):
    """Repetitive text like a Unity scene: many near-identical lines, so deflate does long back-references."""
    rnd = random.Random(seed)
    lines = [("    - target: {fileID: %d, guid: %032x, type: 3}\n      propertyPath: m_LocalPosition.x\n      value: %f\n      objectReference: {fileID: 0}\n" % (rnd.getrandbits(60), rnd.getrandbits(128), rnd.random() * 1000)).encode() for _ in range(4000)]
    out = bytearray()
    while len(out) < mb * 1024 * 1024:
        out += lines[rnd.randrange(len(lines))]
    return bytes(out)


def worker(k, seconds, mb, files, q):
    data = block(k, mb)
    piece = 2 * 1024 * 1024
    pieces = [data[i:i + piece] for i in range(0, len(data), piece)]
    first = [(hashlib.sha1(p).digest(), hashlib.sha1(zlib.compress(p, 1)).digest()) for p in pieces]
    scenes = [(f, pathlib.Path(f).read_bytes()) for f in files]
    scene_first = [hashlib.sha1(zlib.compress(b, 1)).digest() for _, b in scenes]
    rounds = bad_hash = bad_deflate = bad_scene = 0
    end = time.time() + seconds
    while time.time() < end:
        for i, p in enumerate(pieces):
            if hashlib.sha1(p).digest() != first[i][0]:
                bad_hash += 1
            if hashlib.sha1(zlib.compress(p, 1)).digest() != first[i][1]:
                bad_deflate += 1
        for i, (_, b) in enumerate(scenes):
            if hashlib.sha1(zlib.compress(b, 1)).digest() != scene_first[i]:
                bad_scene += 1
        rounds += 1
    q.put((k, rounds, len(pieces), bad_hash, bad_deflate, bad_scene))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--seconds", type=int, default=90)
    ap.add_argument("--procs", type=int, default=8)
    ap.add_argument("--mb", type=int, default=192)
    a = ap.parse_args()
    files = [str(p) for p in sorted(pathlib.Path("Assets/Lulu/Scenes").glob("*.unity"))]
    q = mp.Queue()
    ps = [mp.Process(target=worker, args=(k, a.seconds, a.mb, files, q)) for k in range(a.procs)]
    for p in ps:
        p.start()
    res = [q.get() for _ in ps]
    for p in ps:
        p.join()
    total = [0, 0, 0, 0]
    for k, rounds, n, bh, bd, bs in sorted(res):
        print(f"worker {k}: {rounds} rounds over {n} blocks of 2 MB; wrong hashes {bh}, wrong deflates {bd}, wrong scene deflates {bs}")
        total[0] += rounds * n; total[1] += bh; total[2] += bd; total[3] += bs
    print(f"total: {total[0]} block checks ({total[0] * 2 / 1024:.0f} GB hashed and deflated), {len(files)} scene files; wrong hashes {total[1]}, wrong deflates {total[2]}, wrong scene deflates {total[3]}")


if __name__ == "__main__":
    main()
