#!/usr/bin/env bash
# game-boats (n6): the boats, the landing and the crane (game/tests/BoatsTest.cs) on a real second age, sampled every
# frame at fixed 60, 30 and 120 frames a second: steps and turns between frames, never ahead of the simulation and
# within the sheet's distances, no hulls overlapping or touching a bank, the quay or a lowered drawbridge, the crane's
# lifts adding up to the loads, allocation. Used by tools/check.sh; logs in build/check-logs/boats-*.log.
set -uo pipefail
ROOT=$(cd "$(dirname "$0")/.." && pwd)
GODOT=${GODOT:-godot}
LOGS="$ROOT/build/check-logs"
mkdir -p "$LOGS"
fail=0
for fps in 60 30 120; do
  echo "-- game-boats at $fps fps"
  if ! "$ROOT/tools/godot-test.sh" 'BOATS PASS' timeout 1500 "$GODOT" --headless --path "$ROOT/game" --audio-driver Dummy --fixed-fps "$fps" \
      res://tests/boats.tscn --quit-after 2000000 -- --fps="$fps" >"$LOGS/boats-$fps.log" 2>&1; then
    echo "   FAILED at $fps fps:"; grep -E "FAIL" "$LOGS/boats-$fps.log" | head -5 | sed 's/^/   /'; fail=1
  fi
  grep -E '^BOATS PASS' "$LOGS/boats-$fps.log" | sed 's/^/   /'
done
[ "$fail" = 0 ] && echo "BOATS RATES PASS"
exit $fail
