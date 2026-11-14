"""Compares the corrupt loose objects kept in Logs/git_corrupt/ with their repaired copies, to see how they broke.

    python Tools/git_corrupt_diff.py

For each kept file <sha>: reads the good content with `git cat-file blob <sha>`, compresses nothing itself, and
reports
  · the size of the corrupt file and of the good loose object (if it is still loose);
  · where the two compressed files first differ, how many bytes differ, and in what runs (offset, length, whether
    the corrupt run is all zero, whether it starts or ends on a 4096-byte boundary);
  · how far the corrupt file decompresses before zlib gives up, and whether what it gives up to that point is the
    same as the good content.
Changes nothing.
"""
import pathlib
import subprocess
import zlib


def runs(a, b):
    """Runs of differing bytes over the common length: (start, length)."""
    out, start = [], None
    n = min(len(a), len(b))
    for i in range(n):
        if a[i] != b[i]:
            if start is None:
                start = i
        elif start is not None:
            out.append((start, i - start))
            start = None
    if start is not None:
        out.append((start, n - start))
    return out


def merge(rs, gap=16):
    """Joins runs separated by a few equal bytes (equal by chance inside a damaged stretch)."""
    out = []
    for s, n in rs:
        if out and s - (out[-1][0] + out[-1][1]) <= gap:
            out[-1] = (out[-1][0], s + n - out[-1][0])
        else:
            out.append((s, n))
    return out


def main():
    keep = pathlib.Path("Logs") / "git_corrupt"
    for f in sorted(keep.iterdir()):
        sha = f.name
        bad = f.read_bytes()
        print(f"\n== {sha}  corrupt file {len(bad)} bytes, written {f.stat().st_mtime:.0f}")
        good_content = subprocess.run(["git", "cat-file", "blob", sha], capture_output=True).stdout
        header = b"blob %d\x00" % len(good_content)
        loose = pathlib.Path(".git") / "objects" / sha[:2] / sha[2:]
        if loose.exists():
            good = loose.read_bytes()
            print(f"   good loose object {len(good)} bytes")
            rs = merge(runs(bad, good))
            total = sum(n for _, n in rs)
            print(f"   compressed files differ in {len(rs)} stretch(es), {total} bytes in all" + ("" if len(bad) == len(good) else f"; lengths differ by {len(bad) - len(good)}"))
            for s, n in rs[:12]:
                chunk = bad[s:s + n]
                zero = "all zero" if not any(chunk) else f"{chunk.count(0) * 100 // n}% zero"
                print(f"     at {s} (0x{s:x}, page {s // 4096} + {s % 4096}), {n} bytes, ends at page offset {(s + n) % 4096}; corrupt side {zero}; first bytes {chunk[:12].hex()}")
                # is the corrupt stretch a copy of some other part of the good file?
                if n >= 32:
                    at = good.find(chunk[:32])
                    if at >= 0:
                        print(f"       the same 32 bytes are in the good file at {at} (shifted by {at - s})")
        else:
            print("   the good object is no longer loose (packed): only decompression is checked")
        d = zlib.decompressobj()
        got = b""
        try:
            got = d.decompress(bad)
            print(f"   corrupt file decompresses fully to {len(got)} bytes (good: {len(header) + len(good_content)})")
        except zlib.error as e:
            # feed it in small pieces to see how far it gets
            d = zlib.decompressobj()
            got = b""
            for i in range(0, len(bad), 256):
                try:
                    got += d.decompress(bad[i:i + 256])
                except zlib.error:
                    print(f"   zlib gives up near compressed offset {i} ({e}); {len(got)} bytes came out before that")
                    break
        whole = header + good_content
        same = 0
        for x, y in zip(got, whole):
            if x != y:
                break
            same += 1
        print(f"   the decompressed output matches the good content for the first {same} of {len(whole)} bytes")
        if same < min(len(got), len(whole)):
            print(f"     there the good content reads {whole[same:same + 60]!r}")
            print(f"     and the corrupt one reads   {got[same:same + 60]!r}")


if __name__ == "__main__":
    main()
