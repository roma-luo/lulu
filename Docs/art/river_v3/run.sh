#!/bin/sh
# Usage: sh run.sh MODEL VIEW TAG    VIEW = back | side   (needs GEMINI_API_KEY_HMIND)
set -e
cd "$(dirname "$0")"
python3 ../gen_nanobanana.py --model "$1" --prompt "prompt_$2.txt" --size 1K --ratio 16:9 \
  --out "out/river_canopy_v3_$2_$3.png" \
  refs/1_style_lotus_boat.png refs/2_enclosed_plants.png refs/3_water_colour.png refs/4_green_light.png
