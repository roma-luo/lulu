"""Wait until no process with one of the given image names is running, then exit.

Other sessions' Blender, Unity or Lulu.exe are not ours to stop (CLAUDE.md "磁盘负载"): wait for them instead.
  python Tools/wait_process_gone.py blender.exe Unity.exe          (checks every 10 s, gives up after 25 min)
Exit code 0 = gone, 1 = still running at the deadline.
"""
import subprocess
import sys
import time


def running(name):
    out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq " + name, "/FO", "CSV", "/NH"],
                         capture_output=True, text=True, errors="replace").stdout
    return name.lower() in out.lower()


def main():
    names = sys.argv[1:] or ["blender.exe"]
    deadline = time.time() + 25 * 60
    while time.time() < deadline:
        still = [n for n in names if running(n)]
        if not still:
            print("gone:", ", ".join(names))
            return 0
        time.sleep(10)
    print("still running:", ", ".join(n for n in names if running(n)))
    return 1


if __name__ == "__main__":
    sys.exit(main())
