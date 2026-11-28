# python3 assets/src/models/barge.py  ->  assets/models/barge.glb
# River set: the river barge. n6 round 9 (the boats): rebuilt as a long, slim river barge at the size the game draws it,
# 7.0 m long overall (Z, bow to +Z) and 1.9 m across everything, so the simulation's hull (3.5 by
# 1.0 cells of 2 m; TownRulesRiver.BoatLength / BoatHalfBeam) is the model at scale 1: two pass a quay in 3 cells of
# water. Gunwale 0.8 m above the water; y = 0 is the waterline, the flat bottom 0.35 m below it. (Was a bluff 12 m by
# 4.4 m Dutch barge drawn 1.5x life size.) Same palette, fewer small parts (the ink line
# over a smaller model: game-ink's ceiling): Packed earth sides with a Brick top strake, an open hold amidships inside a painted Brick coaming band, a low
# limewashed deckhouse aft, a rudder (no leeboards, tiller or pennant: their
# outlines doubled the ink).
# Two nodes, so the game can animate and load it:
#   hull   hull, deck, hold, deckhouse, rudder (static)
#   mast   pivot at the mast step on the deck, node translation (0, DECK, MAST_Z). Local +Y is up the mast. To lower the
#          mast aft rotate the node about X by -80 degrees. Mast 4.6 m above the deck; a yard 1.4 m wide at 3.4 m (round 10: was 1.9 m at 3.9 m)
#          carries the sail furled into a Limewash roll (the "sail mark" from above). The game shows the cargo itself, in the good's own load shape and colour (RiverBoats).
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
    # hold amidships: dark floor patch, flush (cargo sits on the floor at DECK), and round it a low coaming
    # (n6 round 10, review r9 item 10: so the empty barge reads as a carrier with a hold, not a long skiff; painted 1 cm proud,
    # not built up: a raised coaming put game-ink's barge at 0.368 of its 0.32)
    m.add_box((0, DECK, 0.0), (1.2, 0.02, 2.9), DARK, bottom=False)
    for z in (-1.5, 1.5):
        m.add_box((0, DECK, z), (1.34, 0.01, 0.14), BAND, bottom=False)
    for x in (-0.64, 0.64):
        m.add_box((x, DECK, 0.0), (0.12, 0.01, 2.9), BAND, bottom=False)
    # deckhouse aft: limewashed walls, a door facing forward, a low roof (two shallow slopes)
    m.add_box((0, DECK, -2.35), (1.2, 0.6, 1.0), "Limewash", bottom=False)
    m.add_gable((0, DECK + 0.6, -2.35), 1.05, 1.4, 0.22, "Slate roof", gable="Limewash", ridge_axis="z")
    # rudder hung on the transom (inside the 7 m)
    plate(m, [(-0.25, -3.2), (0.8, -3.2), (0.8, -3.42), (0.1, -3.62), (-0.25, -3.58)], 0, 0.12, DARK)
    m.add_box((0, GUN - 0.06, 3.22), (0.18, 0.28, 0.22), DARK, bottom=False)              # stem head
    return m


def mast_node():
    """Local frame: origin at the mast foot on the deck, +Y up the mast."""
    m = glb.Mesh()
    m.add_frustum((0, 0, 0), 0.1, 0.07, 4.6, "Packed earth", segments=6, cap_bottom=False)
    m.add_cylinder((0, 4.6, 0), 0.1, 0.09, "Brick", segments=6)                           # truck (mast cap)
    # yard across the boat with the sail furled into a roll round it; n6 round 10 (review r9 item 10): shorter and lower,
    # narrower than the hull (1.4 m of the hull's 1.68 m at the gunwale), so it no longer dominates the barge
    tube(m, (-0.7, 3.4, 0.08), (0.7, 3.4, 0.08), 0.06, DARK, n=4)
    tube(m, (-0.6, 3.4, 0.08), (0.6, 3.4, 0.08), 0.2, "Limewash", n=6)
    return m


parts = [("hull", hull_node()), ("mast", mast_node(), None, (0.0, DECK, MAST_Z))]
for n, mm, *_ in parts:
    print(f"  {n}: {mm.tri_count()} tris")
out = asset_path("models/barge.glb")
print(glb.report(out, glb.write_glb(out, parts, max_tris=600)))
ledger.add("models", out, kind="model", generator=__file__, note=BLOCKED, verified=True,
           used_in="River: the slim river barge, 7.0 by 2.0 m, the simulation's 3.5 by 1.0 cells (nodes hull, mast; the cargo is drawn by the game in the good's shape)")
