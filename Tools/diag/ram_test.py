"""A user-mode memory test: fills most of the free RAM with patterns and checks them, again and again.

    python Tools/ram_test.py [--seconds 240] [--leave-gb 4] [--chunk-mb 256]

Why: git wrote corrupt objects in bursts (Tools/git_write_test.py: one in four for a few minutes, then none for
a thousand), which is what a bad memory cell looks like: only the process that happens to be given that page
is hurt. This takes as many pages as it safely can (all available memory less --leave-gb), so the bad page, if
there is one, is likely to be among them, writes 0x00 / 0xFF / 0x55 / 0xAA / a counting pattern into every byte
and reads each back, and repeats until the time is up. Every mismatch is printed with its place and its bits.

It is not a substitute for Windows Memory Diagnostic or MemTest86 (which test all of memory, outside Windows);
a clean run here does not clear the memory, a mismatch here condemns it. Writes nothing but its output.
"""
import argparse
import ctypes
import time


class MEMORYSTATUSEX(ctypes.Structure):
    _fields_ = [("dwLength", ctypes.c_ulong), ("dwMemoryLoad", ctypes.c_ulong), ("ullTotalPhys", ctypes.c_ulonglong), ("ullAvailPhys", ctypes.c_ulonglong),
                ("ullTotalPageFile", ctypes.c_ulonglong), ("ullAvailPageFile", ctypes.c_ulonglong), ("ullTotalVirtual", ctypes.c_ulonglong),
                ("ullAvailVirtual", ctypes.c_ulonglong), ("ullAvailExtendedVirtual", ctypes.c_ulonglong)]


def memory():
    m = MEMORYSTATUSEX()
    m.dwLength = ctypes.sizeof(m)
    ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(m))
    return m.ullTotalPhys, m.ullAvailPhys


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--seconds", type=int, default=240)
    ap.add_argument("--leave-gb", type=float, default=4.0)
    ap.add_argument("--chunk-mb", type=int, default=256)
    a = ap.parse_args()
    total, avail = memory()
    size = a.chunk_mb * 1024 * 1024
    n = max(1, int((avail - a.leave_gb * 2 ** 30) // size))
    print(f"physical memory {total / 2 ** 30:.1f} GB, available {avail / 2 ** 30:.1f} GB; testing {n} chunks of {a.chunk_mb} MB = {n * size / 2 ** 30:.1f} GB")
    counting = bytes(range(256)) * (size // 256)
    chunks = [bytearray(size) for _ in range(n)]
    errors = passes = 0
    end = time.time() + a.seconds
    patterns = [0x00, 0xFF, 0x55, 0xAA, None]
    while time.time() < end:
        for pat in patterns:
            want = counting if pat is None else bytes([pat]) * size
            for c in chunks:
                c[:] = want
            # read everything back only after everything is written: a cell has time to leak
            for k, c in enumerate(chunks):
                if c != want:
                    for off in range(0, size, 4096):
                        if c[off:off + 4096] != want[off:off + 4096]:
                            for i in range(off, off + 4096):
                                if c[i] != want[i]:
                                    errors += 1
                                    if errors <= 40:
                                        print(f"MISMATCH pass {passes} pattern {'count' if pat is None else hex(pat)} chunk {k} offset {i} (in page {i % 4096}): wrote {want[i]:08b} read {c[i]:08b} xor {want[i] ^ c[i]:08b}; address {ctypes.addressof(ctypes.c_char.from_buffer(c)) + i:#x}")
            if time.time() > end:
                break
        passes += 1
    print(f"{passes} full passes of 5 patterns over {n * size / 2 ** 30:.1f} GB; mismatched bytes: {errors}")


if __name__ == "__main__":
    main()
