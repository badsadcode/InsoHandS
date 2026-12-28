#!/bin/sh
# Builds, lets the bot play, and prints only what matters: any error, and the bot's own lines. All pictures end up on one sheet.
#   tools/play.sh <new folder under shots> [bot options, e.g. --god --seed 7 --time 50 --every 5 --boss --depth 3]
cd "$(dirname "$0")/.." || exit 1; name=$1; shift; root=$(pwd -W 2>/dev/null || pwd)
dotnet build game 2>&1 | grep -E "error|CS[0-9]{4}" | sort -u
"${GODOT:-/f/Godot4.8/Godot_v4.8-stable_mono_win64_console.exe}" --path game --resolution 1920x1080 -- --bot --shots "$root/shots/$name" "$@" 2>&1 | grep -E "ERROR|Exception|^E |^BOT" | cut -c1-230
python - "$name" <<'P'
import glob, sys
from PIL import Image
f = sorted(glob.glob(f'shots/{sys.argv[1]}/*.png'))[:8]; w = Image.new('RGB', (1920, 2160))
for i, p in enumerate(f): w.paste(Image.open(p).convert('RGB').resize((960, 540), Image.LANCZOS), (i % 2 * 960, i // 2 * 540))
w.save(f'shots/{sys.argv[1]}_sheet.png')
P
