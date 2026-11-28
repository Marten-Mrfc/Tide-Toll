# python3 assets/src/models/mooring-pile.py  ->  assets/models/mooring-pile.glb
# River set, n6 round 10 (boats-review-r9 item 7): the mooring pile at a waiting place. One stout driven pile, a little
# out of true, standing 1.7 m out of the water (y = 0 the waterline; it goes on 0.6 m below, so a falling tide shows
# wet timber), with a pale cap, a dark tar band at the waterline, an iron ring on the river side for the boat's line
# and a few turns of rope round its head. At its foot on the bank a short brace pile, so it reads as built, not as a
# stake in the water. The game stands it at the near water's edge ahead of the waiting boat's bow, runs the line
# from the bow to the ring (RiverLanding.Posts.cs) and sets the waiting sign on the brace.
# Local frame: origin at the pile's foot on the waterline; +X the river side; the ring at RING.
import sys, pathlib; sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))  # assets/src
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from common import glb, ledger, asset_path
from _kit import beam, tube

TOP, FOOT = 1.7, -0.6
RING = (0.22, 1.25, 0.0)
m = glb.Mesh()
# the pile: an octagonal post leaning 3 degrees toward the river, Packed earth, tarred dark at the waterline
lean = 0.09
tube(m, (0.0, FOOT, 0.0), (lean * 0.35, 0.25, 0.0), 0.2, "Mud", n=8)
tube(m, (lean * 0.35, 0.25, 0.0), (lean, TOP, 0.0), 0.19, "Packed earth", n=8, r1=0.18)
m.add_cylinder((lean, TOP, 0.0), 0.2, 0.07, "Paper", segments=8)                             # the cap
tube(m, (lean * 0.9, 1.45, 0.0), (lean * 0.92, 1.58, 0.0), 0.215, "Reed and thatch", n=8)    # turns of rope
# the ring for the line, an iron loop on the river side
for a, b in (((0.2, 1.33, -0.1), (0.31, 1.25, 0.0)), ((0.31, 1.25, 0.0), (0.2, 1.17, 0.1)), ((0.2, 1.17, 0.1), (0.2, 1.33, -0.1))):
    tube(m, a, b, 0.035, "Cast-iron green", n=4)
# a brace pile on the bank side, lashed to the main one
beam(m, (-0.85, 0.2, 0.0), (lean * 0.6, 1.0, 0.0), 0.18, 0.18, "Packed earth")
tube(m, (lean * 0.6 - 0.05, 0.93, 0.0), (lean * 0.6 + 0.05, 1.07, 0.0), 0.21, "Reed and thatch", n=6)
out = asset_path("models/mooring-pile.glb")
print(glb.report(out, glb.write_glb(out, [("pile", m)], max_tris=250)))
ledger.add("models", out, kind="model", generator=__file__, verified=True,
           used_in="River: the mooring pile at a waiting place (post 0, and the second berth's place while it is not bought), with the waiting boat's line and sign (RiverLanding.Posts.cs)")
