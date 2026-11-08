#!/bin/sh
# Usage: sh run.sh MODEL h|v TAG   (needs GEMINI_API_KEY_HMIND)
set -e
cd "$(dirname "$0")"
if [ "$2" = v ]; then R=9:16; A="vertical, 9:16"; else R=16:9; A="widescreen, 16:9"; fi
P=/tmp/lulu_prompt_tower_$$.txt
python3 - "$2" "$A" > "$P" <<'PY'
import sys
t=open('prompt_tower.txt').read().replace('ASPECT',sys.argv[2]).replace('LAYOUT',open(f'layout_{sys.argv[1]}.txt').read().strip())
print(t)
PY
python3 ../gen_nanobanana.py --model "$1" --prompt "$P" --size 1K --ratio "$R" \
  --out "out/tower_v2_$2_$3.png" refs/1_scale_transition.png refs/2_tower_top_sky.png refs/3_lotus_stream.jpg
rm -f "$P"
