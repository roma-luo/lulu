#!/bin/sh
# Usage: sh run.sh MODEL RATIO TAG    RATIO = 9:16 | 16:9   (needs GEMINI_API_KEY_HMIND)
set -e
cd "$(dirname "$0")"
case "$2" in 9:16) A="vertical, 9:16";; *) A="widescreen, 16:9";; esac
sed "s/ASPECT/$A/" prompt_tower.txt > /tmp/lulu_prompt_tower_$$.txt
python3 ../gen_nanobanana.py --model "$1" --prompt /tmp/lulu_prompt_tower_$$.txt --size 1K --ratio "$2" \
  --out "out/tower_v3_alt_$3.png" refs/1_composition_v2alt_h.jpg refs/2_tower_sky_style.png refs/3_series_river.jpg
rm -f /tmp/lulu_prompt_tower_$$.txt
