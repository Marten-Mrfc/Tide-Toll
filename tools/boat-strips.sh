#!/usr/bin/env bash
# Boats you can watch (n6): boat strips (game/tests/BoatStrips.cs). A real town (seed 1, payback bot) played into the
# second age until the crane stands; one boat's whole visit and one boat that has to wait for a berth: twelve frames
# each at the normal view and close up, rendered as the screenshot step renders (xvfb, Mobile renderer on Vulkan,
# 1920 x 1080, --fixed-fps 60), the middle 960 x 540 at real pixels; one contact sheet per scene: OUT/boat-SCENE.png
# (and, with --jpeg-dir, a JPEG copy there).
#   tools/boat-strips.sh [OUT_DIR] [--jpeg-dir=DIR] [--only=visit,wait]
# DISPLAY_NUM picks the virtual display (default: any free one). Takes the heavy-run lock's slot: run it under the lock.
set -uo pipefail
ROOT=$(cd "$(dirname "$0")/.." && pwd)
GODOT=${GODOT:-godot}
OUT=${1:-"$ROOT/build/n6/strips"}
shift || true
JPEG=""; ARGS=()
for a in "$@"; do
  case "$a" in
    --jpeg-dir=*) JPEG=${a#--jpeg-dir=} ;;
    *) ARGS+=("$a") ;;
  esac
done
mkdir -p "$OUT/frames"
OUT=$(cd "$OUT" && pwd)
[ -n "$JPEG" ] && mkdir -p "$JPEG" && JPEG=$(cd "$JPEG" && pwd)
rm -f "$OUT"/frames/boat-*
if [ -n "${DISPLAY_NUM:-}" ]; then XVFB=(xvfb-run -n "$DISPLAY_NUM"); else XVFB=(xvfb-run -a); fi
"$ROOT/tools/godot-test.sh" 'BOAT STRIPS PASS' timeout 3000 "${XVFB[@]}" -s '-screen 0 1920x1080x24' "$GODOT" --path "$ROOT/game" \
  --rendering-method mobile --rendering-driver vulkan --audio-driver Dummy --resolution 1920x1080 --fixed-fps 60 \
  res://tests/boat-strips.tscn --quit-after 2000000 -- --out-dir="$OUT" "${ARGS[@]}" || exit 1
python3 "$ROOT/tools/boat-sheet.py" "$OUT" ${JPEG:+"$JPEG"}
