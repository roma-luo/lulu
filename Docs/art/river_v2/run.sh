#!/bin/sh
# Usage: sh run.sh MODEL TAG   (run from this folder; needs GEMINI_API_KEY_HMIND)
set -e
cd "$(dirname "$0")"
MODEL="$1"; TAG="${2:-a}"
python3 ../gen_nanobanana.py --model "$MODEL" --prompt prompt_river_calm_v2.txt --size 1K --ratio 16:9 \
  --out "out/river_calm_v2_${TAG}.png" \
  refs/1_layout.png refs/2_character.png refs/3_water.png refs/4_sky.png \
  refs/5_greens_light.png refs/6_render.png refs/7_warm_light.png
