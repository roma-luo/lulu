#!/usr/bin/env bash
# Runs Blender 5.2 headless. Example: bash Tools/cli/blender.sh --python Tools/blender/river/lotus_leaf.py -- --out Assets/Art/Generated/river/plant_lotus_leaf_v1.fbx
BLENDER="/d/Blender 5.2/blender.exe"
cd "$(dirname "$0")/../.." || exit 1
"$BLENDER" --background --factory-startup "$@"
