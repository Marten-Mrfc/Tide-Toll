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
# The same river at every frame rate: every boat's place each game second (written by the test) must agree between
# 60, 30 and 120 fps within 0.01 cells and 0.01 rad.
if ! python3 - "$LOGS" <<'PY'
import sys, math
d = sys.argv[1]
def load(f):
    out = {}
    try:
        for line in open(f"{d}/boats-trace-{f}.txt"):
            t, i, x, y, h = line.split()
            out[(int(t), int(i))] = (float(x), float(y), float(h))
    except OSError:
        pass
    return out
a = load(60)
bad = 0; worst = 0.0; n = 0
for f in (30, 120):
    b = load(f)
    keys = set(a) & set(b)
    if len(keys) < 0.9 * max(1, len(a)):
        print(f"   boats trace at {f} fps holds {len(keys)} of {len(a)} places at 60 fps"); bad += 1
    for k in keys:
        (x0, y0, h0), (x1, y1, h1) = a[k], b[k]
        dp = max(abs(x0 - x1), abs(y0 - y1)); dh = abs((h0 - h1 + math.pi) % (2 * math.pi) - math.pi)
        worst = max(worst, dp); n += 1
        if dp > 0.01 or dh > 0.01:
            if bad < 5: print(f"   {f} fps differs from 60 at tick {k[0]} boat {k[1]}: {dp:.4f} cells, {dh:.4f} rad")
            bad += 1
print(f"   boats trace: {n} places compared, largest difference {worst:.4f} cells, {bad} differ")
sys.exit(1 if bad else 0)
PY
then fail=1; fi
[ "$fail" = 0 ] && echo "BOATS RATES PASS"
exit $fail
