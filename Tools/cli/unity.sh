#!/usr/bin/env bash
# Runs Unity 6000.0.23f1 in batchmode on this project. Extra arguments are passed through.
# Add -quit yourself except with -runTests. Example: bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.BuildTools.BuildGame -logFile Logs/build.log
UNITY="/c/Program Files/Unity/Hub/Editor/6000.0.23f1/Editor/Unity.exe"
cd "$(dirname "$0")/../.." || exit 1
"$UNITY" -batchmode -nographics -projectPath "$(pwd -W 2>/dev/null || pwd)" "$@"
