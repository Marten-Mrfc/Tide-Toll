# python3 assets/src/models/barge.py  ->  assets/models/barge.glb
# River set: the river barge. n6 round 9 (the boats): rebuilt as a long, slim river barge at the size the game draws it,
# 7.0 m long overall (Z, bow to +Z) and 2.0 m across everything (leeboards included), so the simulation's hull (3.5 by
# 1.0 cells of 2 m; TownRulesRiver.BoatLength / BoatHalfBeam) is the model at scale 1: two pass a quay in 3 cells of
# water. Gunwale 0.8 m above the water; y = 0 is the waterline, the flat bottom 0.35 m below it. (Was a bluff 12 m by
# 4.4 m Dutch barge drawn 1.5x life size.) Same palette and parts as before: Packed earth sides with a Brick top strake
# and a Limewash boot stripe, an open hold amidships with a coaming, a low limewashed deckhouse aft, a rudder with a
# tiller, slim leeboards hauled up against the sides, bollards fore and aft.
# Two nodes, so the game can animate and load it:
#   hull   hull, deck, hold, deckhouse, rudder, leeboards (static)
#   mast   pivot at the mast step on the deck, node translation (0, DECK, MAST_Z). Local +Y is up the mast. To lower the
#          mast aft rotate the node about X by -80 degrees. Mast 4.6 m above the deck; a yard 1.9 m wide at 3.9 m
#          carries the sail furled into a Limewash roll (the "sail mark" from above); a Brick pennant at the top
#          points aft. The game shows the cargo itself, in the good's own load shape and colour (RiverBoats).
import sys, pathlib; sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))  # assets/src
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from common import glb, ledger, asset_path
from _kit import beam, tube, plate, hull, cap
BLOCKED = "free asset sites (kenney.nl, quaternius.com, polyhaven.com, ambientcg.com, opengameart.org, freesound.org) blocked from the build container, checked 2026-11-25, so made in code"

GUN, KEEL, DECK = 0.8, -0.35, 0.7
MAST_Z = 1.3
HALF = [(0.0, 3.35), (0.42, 3.15), (0.72, 2.65), (0.84, 1.9), (0.84, -2.3), (0.76, -2.95), (0.55, -3.25)]
HULL, BAND, DECKC, DARK = "Packed earth", "Brick", "Trail earth", "Mud"
import math
from _kit import loft


def hull_node():
    m = glb.Mesh()
    hull(m, HALF, GUN, KEEL, 0.82, 0.9, dict(side=HULL, bottom=DARK, band=BAND, deck=DECKC), inner=(0.88, 0.96),
         deck=DECK, dz_keel=-0.05)
    # boot stripe: a Limewash band round the hull just above the waterline, standing 2 cm proud
    out = HALF + [(-x, z) for x, z in reversed(HALF[1:])]
    out = [p for i, p in enumerate(out) if i == 0 or p != out[i - 1]]
    if out[-1] == out[0]:
        out = out[:-1]

    def ring(y, grow):
        t = (y - KEEL) / (GUN - KEEL)
        sx, sz, dz = 0.82 + 0.18 * t, 0.9 + 0.1 * t, -0.05 * (1 - t)
        return [(x * sx * grow + (0.02 if x > 0 else -0.02 if x < 0 else 0), y, z * sz * grow + dz) for x, z in out]
    loft(m, ring(0.08, 1.0), ring(0.26, 1.0), "Limewash")
    # hold amidships: dark floor patch with a coaming round it (cargo sits on the floor at DECK)
    m.add_box((0, DECK, 0.0), (1.2, 0.02, 2.9), DARK, bottom=False)
    for x in (-0.68, 0.68):
        m.add_box((x, DECK, 0.0), (0.12, 0.18, 3.0), "Packed earth", bottom=False)
    for z in (-1.5, 1.5):
        m.add_box((0, DECK, z), (1.48, 0.18, 0.12), "Packed earth", bottom=False)
    # mast step (two cheeks either side of the mast foot, just forward of the hold)
    for x in (-0.16, 0.16):
        m.add_box((x, DECK, MAST_Z + 0.4), (0.1, 0.5, 0.3), DARK, bottom=False)
    # deckhouse aft: limewashed walls, a door facing forward, a low roof (two shallow slopes)
    m.add_box((0, DECK, -2.35), (1.2, 0.6, 1.0), "Limewash", bottom=False)
    m.add_box((0, DECK, -1.84), (0.4, 0.48, 0.06), DARK, bottom=False)                   # door
    m.add_gable((0, DECK + 0.6, -2.35), 1.05, 1.4, 0.22, "Slate roof", gable="Limewash", ridge_axis="z")
    # rudder hung on the transom, with a tiller over the deckhouse roof (all inside the 7 m)
    plate(m, [(-0.25, -3.2), (0.8, -3.2), (0.8, -3.42), (0.1, -3.62), (-0.25, -3.58)], 0, 0.12, DARK)
    beam(m, (0, 1.05, -3.4), (0, 1.3, -2.6), 0.09, 0.09, "Packed earth")
    # leeboards: slim fan-shaped boards hauled up flat against the sides at midships (the width stays 2.0 m)
    for sx in (-1, 1):
        x = sx * 0.92
        plate(m, [(0.85, 0.35), (0.85, -0.25), (0.05, -0.75), (0.05, 0.75)], x, 0.08, BAND, edge=DARK)
        m.add_box((sx * 0.9, GUN - 0.04, 0.05), (0.12, 0.12, 0.2), DARK, bottom=DARK)      # pivot block
    # bollards at the bow and stern for the mooring lines
    for x, z in ((-0.5, 2.7), (0.5, 2.7), (-0.5, -1.65), (0.5, -1.65)):
        m.add_box((x, DECK, z), (0.16, 0.24, 0.16), DARK, bottom=False)
        m.add_box((x, DECK + 0.24, z), (0.2, 0.05, 0.2), "Paper", bottom="Paper")
    m.add_box((0, GUN - 0.06, 3.22), (0.18, 0.28, 0.22), DARK, bottom=False)              # stem head
    return m


def mast_node():
    """Local frame: origin at the mast foot on the deck, +Y up the mast."""
    m = glb.Mesh()
    m.add_frustum((0, 0, 0), 0.1, 0.07, 4.6, "Packed earth", segments=6, cap_bottom=False)
    m.add_cylinder((0, 4.6, 0), 0.1, 0.09, "Brick", segments=6)                           # truck (mast cap)
    # yard across the boat with the sail furled into a roll round it (inside the hull's 2 m width)
    tube(m, (-0.95, 3.9, 0.08), (0.95, 3.9, 0.08), 0.06, DARK, n=4)
    tube(m, (-0.82, 3.9, 0.08), (0.82, 3.9, 0.08), 0.24, "Limewash", n=6)
    for x in (-0.4, 0.4):                                                                # gaskets (ties)
        tube(m, (x - 0.05, 3.9, 0.08), (x + 0.05, 3.9, 0.08), 0.26, DARK, n=6, ends=False)
    # pennant: a long triangle flying aft from the top, a little thick so it shows from above
    plate(m, [(4.5, -0.03), (4.28, -0.03), (4.4, -1.0)], 0, 0.12, "Brick")
    return m


parts = [("hull", hull_node()), ("mast", mast_node(), None, (0.0, DECK, MAST_Z))]
for n, mm, *_ in parts:
    print(f"  {n}: {mm.tri_count()} tris")
out = asset_path("models/barge.glb")
print(glb.report(out, glb.write_glb(out, parts, max_tris=600)))
ledger.add("models", out, kind="model", generator=__file__, note=BLOCKED, verified=True,
           used_in="River: the slim river barge, 7.0 by 2.0 m, the simulation's 3.5 by 1.0 cells (nodes hull, mast; the cargo is drawn by the game in the good's shape)")
