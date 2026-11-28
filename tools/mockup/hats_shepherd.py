#!/usr/bin/env python3
"""Builds docs/plans/n7/mockup/hats-shepherd.png (the game review of n7 step 3, item 4: the shepherd's hat against the
carrier's kerchief and a Helper's hair) from the real frames of game/tests/AssetAudit.Shepherd.cs
(asset-audit.tscn -- --shepherd --shepherd-window=WxH --no-town --out-dir=DIR, at 1920x1080 and 1280x720).
Each frame is cropped to where it differs from sh-ground-<size>.png; true size, and the 1920 frames once more at 2 x.

    python3 tools/mockup/hats_shepherd.py SHOTS_DIR OUT_PNG
"""
import sys, pathlib
from PIL import Image, ImageChops, ImageDraw

BG = (226, 216, 196)
INK = (43, 38, 32)
HATS = ["today: Slate felt hat", "a. Wet mudflat, Limewash band", "b. Slate brim, Limewash crown", "c. brim 0.48, tall Slate crown",
        "d. Concrete felt hat"]
TUNICS = ["Brick", "Packed earth", "Cast-iron green", "Mud", "Soot brick"]


def main():
    src, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    parts = []
    for size in ("1920x1080", "1280x720"):
        ground = Image.open(src / f"sh-ground-{size}.png").convert("RGB")
        for name in ("grid", "groups"):
            im = Image.open(src / f"sh-{name}-{size}.png").convert("RGB")
            d = ImageChops.difference(im, ground).convert("L").point(lambda v: 255 if v > 18 else 0)
            b = d.getbbox()
            m = 12
            c = im.crop((b[0] - m, b[1] - m, b[2] + m, b[3] + m))
            parts.append((size, name, c))
    y = 60
    board = Image.new("RGB", (6000, 5000), BG)
    maxx = 1900
    D = ImageDraw.Draw(board)
    D.text((20, 14), "The shepherd's hat: today's and four candidates. Real frames from the game (AssetAudit.Shepherd.cs) at the "
           "play view's metres per pixel. Grid: rows top to bottom = " + "; ".join(HATS) + ".", fill=INK)
    D.text((20, 32), "Grid columns = tunic colours " + ", ".join(TUNICS) + ". Groups: one column per hat (same order, left to right); "
           "down each column: beside a carrier, behind a reaper in a queue, beside a Helper's dark hair.", fill=INK)
    for size in ("1920x1080", "1280x720"):
        D.text((20, y), f"True size in a {size} window", fill=INK)
        y += 18
        x = 20
        h = 0
        for (sz, name, c) in parts:
            if sz != size:
                continue
            board.paste(c, (x, y))
            x += c.width + 30
            h = max(h, c.height)
        maxx = max(maxx, x)
        y += h + 30
    D.text((20, y), "2 x (the 1920 x 1080 frames enlarged without smoothing)", fill=INK)
    y += 18
    x = 20
    h = 0
    for (sz, name, c) in parts:
        if sz != "1920x1080":
            continue
        c2 = c.resize((c.width * 2, c.height * 2), Image.NEAREST)
        board.paste(c2, (x, y))
        x += c2.width + 30
        h = max(h, c2.height)
    maxx = max(maxx, x)
    y += h + 20
    board = board.crop((0, 0, maxx, y))
    out.parent.mkdir(parents=True, exist_ok=True)
    board.save(out)
    print(f"wrote {out} {board.size}")


if __name__ == "__main__":
    main()
