"""Write a copy of Tools/river/river_tune.json for autopilot runs at speed 4, with the values that only make sense for a test.

river_tune.json is baked into the build (Editor/RiverTuneBake), so a value changed in it just for a test would go into the game
if it were not put back. This writes Logs/tune_test.json instead:
  fall.up_in 0.5   (the look-up camera blends in over real time: at 4x the autopilot's screenshot comes before 2 s have passed)
Pass more overrides as name=value (numbers, or a,b,c for arrays):
  python Tools/river/make_test_tune.py under.rip_scale=5.5 under.ray_fan=14
Then: Lulu.exe ... -river-tune "<absolute path>/Logs/tune_test.json"
"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "Tools", "river", "river_tune.json")
OUT = os.path.join(ROOT, "Logs", "tune_test.json")


def main():
    overrides = {"fall.up_in": "0.5"}
    for a in sys.argv[1:]:
        name, _, value = a.partition("=")
        overrides[name] = "[" + value + "]" if "," in value else value
    text = open(SRC, encoding="utf-8").read()
    for name, value in overrides.items():
        pat = re.compile(r'("' + re.escape(name) + r'"\s*:\s*)(\[[^\]]*\]|[^,\n}]+)')
        text, n = pat.subn(lambda m: m.group(1) + value, text, count=1)
        if n == 0:
            # not in the file yet: put it in front of the closing brace
            i = text.rstrip().rfind("}")
            head = text[:i].rstrip()
            text = head + ("" if head.endswith(",") or head.endswith("{") else ",") + '\n  "' + name + '": ' + value + "\n}\n"
        print(name, "=", value, "(added)" if n == 0 else "")
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    open(OUT, "w", encoding="utf-8").write(text)
    print("->", OUT)


if __name__ == "__main__":
    main()
