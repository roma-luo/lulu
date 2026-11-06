#!/bin/sh
# Usage: sh run_detail.sh MODEL sealed|opening TAG   (needs GEMINI_API_KEY_HMIND)
set -e
cd "$(dirname "$0")"
python3 ../gen_nanobanana.py --model "$1" --prompt "prompt_$2_detail.txt" --size 1K --ratio 16:9 \
  --out "out/river_v4_$2_detail_$3.png" refs/0_approved_v3_nb21.jpg refs/1_style_lotus_boat.png refs/2_water_colour.png refs/3_green_light.png refs/4_detail_density.png
