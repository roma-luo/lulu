"""Second look at the corrupt git objects: what text is actually inside them?

    python Tools/git_corrupt_diff2.py

Inflates each kept corrupt object without its checksum (raw deflate), and lines its text up with the good text:
every stretch where they differ, with its offset in the file, the length on each side, and whether the corrupt
side's text is found elsewhere in the good file (a stale or shifted copy) or differs from it by single bits.
For short differences in the compressed bytes, prints both sides and their XOR. Changes nothing.
"""
import difflib
import pathlib
import subprocess
import zlib


def raw_inflate(bad):
    d = zlib.decompressobj(-15)
    out = b""
    data = bad[2:]
    for i in range(0, len(data), 64):
        try:
            out += d.decompress(data[i:i + 64])
        except zlib.error as e:
            return out, f"stopped near compressed offset {i + 2}: {e}"
    return out, "inflated to the end"


def main():
    keep = pathlib.Path("Logs") / "git_corrupt"
    for f in sorted(keep.iterdir()):
        sha = f.name
        bad = f.read_bytes()
        good_content = subprocess.run(["git", "cat-file", "blob", sha], capture_output=True).stdout
        whole = b"blob %d\x00" % len(good_content) + good_content
        head = len(whole) - len(good_content)
        got, how = raw_inflate(bad)
        print(f"\n== {sha}: {how}; corrupt text {len(got)} bytes, good {len(whole)}")
        loose = pathlib.Path(".git") / "objects" / sha[:2] / sha[2:]
        if loose.exists():
            good = loose.read_bytes()
            n = min(len(good), len(bad))
            diff = [i for i in range(n) if good[i] != bad[i]]
            if 0 < len(diff) <= 16:
                for i in diff:
                    print(f"   compressed byte {i}: good {good[i]:08b}  corrupt {bad[i]:08b}  xor {good[i] ^ bad[i]:08b}")
        # line the two texts up by lines (they are YAML): cheap and exact enough
        a, b = whole.split(b"\n"), got.split(b"\n")
        sm = difflib.SequenceMatcher(None, a, b, autojunk=False)
        off_a = [0]
        for line in a:
            off_a.append(off_a[-1] + len(line) + 1)
        shown = 0
        ops = [op for op in sm.get_opcodes() if op[0] != "equal"]
        print(f"   {len(ops)} differing stretch(es) of lines")
        for tag, i1, i2, j1, j2 in ops:
            if shown >= 6:
                break
            shown += 1
            ga, gb = b"\n".join(a[i1:i2]), b"\n".join(b[j1:j2])
            at = off_a[i1] - head
            print(f"   {tag} at file offset {at} (page {at // 4096} + {at % 4096}; 64K block {at // 65536} + {at % 65536}): good {len(ga)} bytes / corrupt {len(gb)} bytes")
            print(f"     good:    {ga[:160]!r}")
            print(f"     corrupt: {gb[:160]!r}")
            if len(ga) == len(gb):
                x = [(k, ga[k] ^ gb[k]) for k in range(len(ga)) if ga[k] != gb[k]]
                print(f"     same length; {len(x)} bytes differ" + (f"; xors {[format(v, '08b') for _, v in x[:8]]}" if len(x) <= 8 else ""))
            if len(gb) >= 24:
                probe = gb[len(gb) // 2 - 12:len(gb) // 2 + 12]
                where = whole.find(probe)
                if where >= 0:
                    print(f"     the middle of the corrupt stretch is text from good file offset {where - head} ({where - head - at - len(gb) // 2 + 12:+d} from here)")


if __name__ == "__main__":
    main()
