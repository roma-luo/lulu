"""One-off: are two GLBs the same model? Compares the JSON (minus volatile bits) and the binary buffer.

    python Tools/diag/glb_compare.py <a.glb> <b.glb>
"""
import json
import struct
import sys


def read(path):
    data = open(path, "rb").read()
    magic, ver, length = struct.unpack_from("<4sII", data, 0)
    off, chunks = 12, {}
    while off < len(data):
        clen, ctype = struct.unpack_from("<I4s", data, off)
        chunks[ctype] = data[off + 8:off + 8 + clen]
        off += 8 + clen
    return json.loads(chunks[b"JSON"].rstrip(b" \x00").decode()), chunks.get(b"BIN\x00", b"")


ja, ba = read(sys.argv[1])
jb, bb = read(sys.argv[2])
print("[glb] binary buffers identical:", ba == bb, len(ba), len(bb))
for k in sorted(set(ja) | set(jb)):
    if ja.get(k) != jb.get(k):
        print("[glb] JSON differs at", k)
        print("   a:", json.dumps(ja.get(k))[:600])
        print("   b:", json.dumps(jb.get(k))[:600])
