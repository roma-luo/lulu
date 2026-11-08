#!/bin/sh
# Usage: sh run.sh MODEL level|up TAG   (needs GEMINI_API_KEY_HMIND)
set -e
cd "$(dirname "$0")"
P=/tmp/lulu_prompt_tower3_$$.txt
python3 - "$2" > "$P" <<'PY'
import sys
print(open('prompt_base.txt').read().replace('VIEW', open(f'view_{sys.argv[1]}.txt').read().strip(), 1))
PY
python3 ../gen_nanobanana.py --model "$1" --prompt "$P" --size 1K --ratio 16:9 \
  --out "out/tower_v3_$2_$3.png" refs/1_approved_v2_alt_h.jpg refs/2_scale.png refs/3_lotus_stream.jpg
rm -f "$P"
