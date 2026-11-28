using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// Round n3 (asset track RV): the drawbridge drawn from its model's parts (drawbridge.py): the frame (pier and the two
/// towers) stands still, the leaf and the balance beam turn by the same angle about their pivots, the chains follow
/// the beam's tip (beam, leaf and chains are a parallelogram, so the chains hang straight), and the signal arm stands
/// up while the leaf is raised. Before this round the whole model, towers and all, was stretched and tipped as one.
/// </summary>
public partial class RiverLayer
{
    private const string LiftModel = "drawbridge-lift";
    // Model frame (drawbridge.py): hinge at (0, DECK, HZ), beam pivot DECK + H above the deck, the leaf LEAF long.
    private const float DbDeck = 0.9f, DbH = 3.6f, DbHz = 2f, DbLeaf = 6f;
    private Node3D? _dbBeam, _dbChains, _dbSignal;

    /// <summary>The lifting section, hinged at a (near bank) with its leaf reaching to mid. Sets _lift (the leaf).</summary>
    private void MakeDrawbridge(Node3D root, Vector3 a, Vector3 mid)
    {
        _dbBeam = _dbChains = _dbSignal = null;
        var d = mid - a;
        float len = Math.Max(0.5f, d.Length());
        d /= len;
        _liftLen = len;
        if (!ModelLib.HasPart(LiftModel, "leaf") || !ModelLib.HasPart(LiftModel, "beam"))
        {
            // Stand-in: the old way, one stretched piece tipped about the hinge.
            var hinge = new Node3D { Name = "Hinge", Position = a, Rotation = new Vector3(0, MathF.Atan2(-d.Z, d.X), 0) };
            _lift = new Node3D { Name = "Leaf" };
            hinge.AddChild(_lift);
            _lift.AddChild(Stretch(ModelLib.Pick(LiftModel, "footbridge-span"), Vector3.Zero, new Vector3(len, 0, 0), 3f));
            root.AddChild(hinge);
            return;
        }
        float s = Math.Clamp(len / DbLeaf, 0.6f, 1.6f);
        // Local -Z (the leaf's way) toward the far bank; the model's hinge (0, 0, HZ) lands on a.
        var rig = new Node3D { Name = "Hinge", Rotation = new Vector3(0, MathF.Atan2(-d.X, -d.Z), 0), Scale = new Vector3(PassWidth / (2 * DbHalfW), s, s) };
        rig.Position = a + d * DbHz * s;
        rig.AddChild(ModelLib.PartInstance(LiftModel, "frame", "Frame"));
        var leaf = ModelLib.PartInstance(LiftModel, "leaf", "Leaf");
        rig.AddChild(leaf);
        _lift = leaf;
        _dbBeam = ModelLib.PartInstance(LiftModel, "beam", "Beam");
        rig.AddChild(_dbBeam);
        if (ModelLib.HasPart(LiftModel, "chains")) { _dbChains = ModelLib.PartInstance(LiftModel, "chains", "Chains"); rig.AddChild(_dbChains); }
        if (ModelLib.HasPart(LiftModel, "signal")) { _dbSignal = ModelLib.PartInstance(LiftModel, "signal", "Signal"); rig.AddChild(_dbSignal); }
        root.AddChild(rig);
    }

    /// <summary>Poses the drawbridge for a leaf angle (radians, 0 down).</summary>
    private void DrawbridgePose(float angle)
    {
        if (_lift == null) return;
        if (_dbBeam == null) { _lift.Rotation = new Vector3(0, 0, angle); return; }
        _lift.Rotation = new Vector3(angle, 0, 0);
        _dbBeam.Rotation = new Vector3(angle, 0, 0);
        if (_dbChains != null)
            _dbChains.Position = new Vector3(0, DbDeck + DbH + DbLeaf * MathF.Sin(angle), DbHz - DbLeaf * MathF.Cos(angle));
        if (_dbSignal != null)
            _dbSignal.Rotation = new Vector3(0, 0, Math.Clamp(angle / 0.6f, 0f, 1f) * MathF.PI / 2f);
    }

    // n6 round 10: where the leaf opens (map cells): hinged at _dbHinge, reaching _dbLen toward _dbDir (+1 east).
    private double _dbHinge, _dbLen;
    private int _dbDir;
    private bool _dbPlanned;
    /// <summary>Half the drawn bridge's width (cells; <see cref="PassWidth"/>): its drawn rows are its row's middle plus and
    /// minus this, the simulation's passage.</summary>
    public double DeckHalf { get; private set; } = 0.5;
    private const float DbHalfW = 2.0f;
    /// <summary>n6 round 10: the drawn bridge (leaf, frame and fixed span) is as wide as the simulation's passage, one row
    /// (metres): a hull out of the passage, which the simulation lowers the leaf behind, is out from under the bridge.</summary>
    public const float PassWidth = 2.0f;
    /// <summary>Room the opening keeps each side of a hull (cells).</summary>
    public const double OpenMargin = 0.15;
    public const float LeafUp = 1.2f;

    /// <summary>For tests: the water under no part of the bridge at leaf angle `angle` (cells across): from the raised
    /// leaf's tip (seen from above) to where the fixed span begins.</summary>
    public bool Opening(float angle, out double lo, out double hi)
    {
        lo = hi = 0;
        if (!_dbPlanned) return false;
        double tip = _dbHinge + _dbDir * _dbLen * Math.Cos(angle), split = _dbHinge + _dbDir * _dbLen;
        lo = Math.Min(tip, split); hi = Math.Max(tip, split);
        return true;
    }

    /// <summary>The across range (cells) of a rigid hull (middle x, y; heading ux, uy; half length hl, half beam hb)
    /// where it lies between rows y0 and y1; false when no part of it does.</summary>
    public static bool HullAcross(double x, double y, double ux, double uy, double hl, double hb, double y0, double y1, out double lo, out double hi)
    {
        lo = double.MaxValue; hi = double.MinValue;
        double px = -uy, py = ux;
        for (int k = 0; k < 4; k++)
        {
            int k2 = (k + 1) % 4;
            Corner(k, x, y, ux, uy, px, py, hl, hb, out double ax, out double ay);
            Corner(k2, x, y, ux, uy, px, py, hl, hb, out double bx, out double by);
            if (ay >= y0 && ay <= y1) { lo = Math.Min(lo, ax); hi = Math.Max(hi, ax); }
            for (int e = 0; e < 2; e++)
            {
                double yc = e == 0 ? y0 : y1;
                if ((ay - yc) * (by - yc) < 0)
                {
                    double xc = ax + (bx - ax) * (yc - ay) / (by - ay);
                    lo = Math.Min(lo, xc); hi = Math.Max(hi, xc);
                }
            }
        }
        return hi >= lo;
    }

    private static void Corner(int k, double x, double y, double ux, double uy, double px, double py, double hl, double hb, out double cx, out double cy)
    {
        double a = k < 2 ? hl : -hl, b = k == 0 || k == 3 ? hb : -hb;
        cx = x + ux * a + px * b; cy = y + uy * a + py * b;
    }

    /// <summary>The leaf's plan for drawbridge link l: hinged on the west (near) bank (true) or the east, and its length
    /// (metres), so that the raised leaf leaves every hull's across range on the boats' line through the bridge's rows
    /// (both kinds, every quarter-tenth of a row) inside the opening, OpenMargin each side; preferring the near bank.</summary>
    private bool LeafPlan(RiverLink l, out float lengthM)
    {
        var rp = _plan!;
        int n = l.Px.Length;
        double ax = l.Px[0], bx = l.Px[n - 1];
        int row = rp.DrawRow;
        bool west = true; double lw = 0, le = 0, slackW = 0, slackE = 0, lo = 0, hi = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            double y0 = row + 0.5 - DeckHalf, y1 = row + 0.5 + DeckHalf;
            lo = double.MaxValue; hi = double.MinValue;
            for (int k = 0; k < 2; k++)
            {
                double hl = TownRulesRiver.BoatLength[k] / 2, hb = TownRulesRiver.BoatHalfBeam[k];
                for (double y = y0 - hl - 0.5; y <= y1 + hl + 0.5; y += 0.025)
                {
                    double x = Town.LineAt(rp, k, y);
                    Town.LineDir(rp, k, y, out double ux, out double uy);
                    if (HullAcross(x, y, ux, uy, hl, hb, y0, y1, out double l0, out double h0)) { lo = Math.Min(lo, l0); hi = Math.Max(hi, h0); }
                }
            }
            double need0 = lo - OpenMargin, need1 = hi + OpenMargin, width = bx - ax;
            double cosUp = Math.Cos(LeafUp), minL = 0.6 * DbLeaf / Cell, maxL = Math.Min(1.6 * DbLeaf / Cell, width - 0.2);
            // west hinge: the leaf reaches past need1; its raised tip short of need0
            lw = Math.Clamp(Math.Max(need1 - ax, width / 2), minL, maxL);
            slackW = Math.Min(ax + lw - need1, need0 - (ax + lw * cosUp));
            le = Math.Clamp(Math.Max(bx - need0, width / 2), minL, maxL);
            slackE = Math.Min(need0 - (bx - le), (bx - le * cosUp) - need1);
            west = slackW >= 0 || slackW >= slackE;
            double len = west ? lw : le;
            DeckHalf = PassWidth / 2 / Cell;
        }
        _dbDir = west ? 1 : -1; _dbHinge = west ? ax : bx; _dbLen = west ? lw : le; _dbPlanned = true;
        GD.Print($"DRAWBRIDGE plan: row {row}, water {ax + 0.5:0.00}..{bx - 0.5:0.00}, hulls {lo:0.00}..{hi:0.00}, hinge {(west ? "west" : "east")}, leaf {_dbLen:0.00} cells, slack west {slackW:0.00} east {slackE:0.00}");
        lengthM = (float)(_dbLen * Cell);
        return west;
    }

    /// <summary>n6 round 10: whether a point (metres) lies within 1.6 cells of where a barge's bow lies at post 0 (its
    /// pile stands half a row ahead of it): the ford's stepping stones keep off it.</summary>
    private bool NearPile(Vector3 at)
    {
        var rp = _plan!;
        Town.PlacePose(rp, Town.PlacePost0, (int)BoatKind.Barge, out double x, out double y, out _, out double uy);
        double by = y - uy * (TownRulesRiver.BoatLength[(int)BoatKind.Barge] / 2 + 0.25);
        double dx = at.X / Cell - Town.WestAt(rp, by), dy = at.Z / Cell - by;
        return dx * dx + dy * dy < 1.6 * 1.6;
    }
}
