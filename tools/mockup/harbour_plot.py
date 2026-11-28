#!/usr/bin/env python3
"""n6 round 9: top-down plots of the river about the landing from the plan (the harbour pool).

Reads build/n6/harbour/harbour-SEED.json (dotnet run --project tools/TideToll.Tools -c Release -- harbour --seeds 1,3,6,9)
and draws, per seed, the river before the carve (the map's water) and after (with the pool): water cells, pool cells,
cells the pool may not take (grey), the quay's face, a barge and a rowboat at each berth and at post 0, the barge's line
(blue) and the rowboat's (green). One sheet: docs/plans/n6/strips/harbour-pool.png.
"""
import json, math, sys, os
from PIL import Image, ImageDraw, ImageFont

SRC = sys.argv[1] if len(sys.argv) > 1 else "build/n6/harbour"
OUT = sys.argv[2] if len(sys.argv) > 2 else "docs/plans/n6/strips/harbour-pool.png"
SEEDS = [int(s) for s in (sys.argv[3] if len(sys.argv) > 3 else "1,3,6,9").split(",")]
C = 14  # pixels a cell
COL = {"w": (120, 160, 200), "p": (70, 120, 190), "t": (175, 170, 160), ".": (225, 215, 190)}

def panel(d, after):
    y0, y1 = d["y0"], d["y1"]
    xs = [i for row in d["rows"] for i, ch in enumerate(row) if ch in "wp"]
    x0, x1 = max(0, min(xs) - 6), min(d["n"], max(xs) + 7)
    W, H = (x1 - x0) * C, (y1 - y0 + 1) * C
    im = Image.new("RGB", (W, H + 22), (255, 255, 255))
    g = ImageDraw.Draw(im)
    for j, row in enumerate(d["rows"]):
        for x in range(x0, x1):
            ch = row[x]
            if ch == "p" and not after: ch = "."
            g.rectangle([(x - x0) * C, j * C + 22, (x - x0 + 1) * C - 1, (j + 1) * C + 21], fill=COL[ch])
    P = lambda x, y: ((x - x0) * C, (y - y0) * C + 22)
    if after:
        # the quay's face along its rows
        qa, qb, face = d["quay"]
        pts = []
        for j, w in enumerate(d["west"]):
            y = y0 + j
            for yy in (y, y + 1):
                if qa <= yy + 0.5 <= qb: pts.append(P(w + face, yy))
        if len(pts) > 1: g.line(pts, fill=(110, 70, 40), width=3)
        for k, col in ((1, (30, 60, 200)), (0, (30, 150, 60))):
            pts = [P(x, y) for x, y in d["line"][k] if y0 <= y <= y1 + 1]
            g.line(pts, fill=col, width=2)
        for pl in d["places"]:
            h, w, ux, uy = pl["h"], pl["w"], pl["ux"], pl["uy"]
            cs = [(pl["x"] + a * h * ux - b * w * uy, pl["y"] + a * h * uy + b * w * ux) for a, b in ((1, 1), (1, -1), (-1, -1), (-1, 1))]
            g.polygon([P(*c) for c in cs], outline=(150, 40, 30) if pl["kind"] == 1 else (240, 240, 240), width=2)
    title = f"seed {d['seed']} {'after' if after else 'before'}"
    if after: title += f": pool {d['poolQuay']}+{d['poolPost']} cells" + (" (stack)" if d["stack"] else "")
    g.text((4, 4), title, fill=(0, 0, 0))
    return im

ims = []
for s in SEEDS:
    d = json.load(open(os.path.join(SRC, f"harbour-{s}.json")))
    ims.append((panel(d, False), panel(d, True)))
W = sum(a.width + b.width + 24 for a, b in ims)
H = max(max(a.height, b.height) for a, b in ims)
sheet = Image.new("RGB", (W, H + 30), (255, 255, 255))
g = ImageDraw.Draw(sheet)
g.text((6, 6), "Harbour pool: water (light blue), pool (dark blue), may not be carved (grey), quay face (brown), barge places (red), rowboat places (white), barge line (blue), rowboat line (green)", fill=(0, 0, 0))
x = 0
for a, b in ims:
    sheet.paste(a, (x, 30)); x += a.width + 4
    sheet.paste(b, (x, 30)); x += b.width + 20
os.makedirs(os.path.dirname(OUT), exist_ok=True)
sheet.save(OUT)
print(OUT, sheet.size)
