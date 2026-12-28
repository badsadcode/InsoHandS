#!/bin/sh
# Exports the game as one EXE with everything inside: build/InsoHandS.exe
cd "$(dirname "$0")/.." || exit 1; mkdir -p build
"${GODOT:-/f/Godot4.8/Godot_v4.8-stable_mono_win64_console.exe}" --path game --headless --export-release "Windows Desktop" ../build/InsoHandS.exe 2>&1 | grep -iE "error|warning|fail" | cut -c1-240
ls -la build
