using System;

namespace TideToll.Sim.Town;

/// <summary>
/// n6 round 9: the river's geometry for boats, worked out once with the plan (RiverPlan) and read by the traffic, the
/// drawing and the tests. Hulls are rigid rectangles (TownRulesRiver.BoatLength by twice BoatHalfBeam).
/// <list type="bullet">
/// <item><b>The banks</b>: each row's water edges (RiverPlan.West/East), interpolated between row middles; along the quay
/// the near limit is the quay's face (<see cref="QuayFace"/> into the water).</item>
/// <item><b>The mover's line</b> (RiverPlan.LineX, per kind, every <see cref="LineStep"/> rows): every boat under way
/// sails on it, both ways (nobody passes anybody under way). Down to <see cref="RiverPlan.LieBottom"/> (the stretch where
/// boats lie: berths, posts, the gate) the hull lies hard against the far bank, the drawing's margin off it; below, it
/// eases over <see cref="EaseRows"/> rows onto the water's own middle (the hull equally far from both banks). Laid off
/// the real banks, not off a smoothed middle; the hull's heading is the line's chord over its length.</item>
/// <item><b>The places</b>: a berth (straight, <see cref="LieOff"/> off the quay's face), a post or the gate (along the
/// near bank's chord over the hull's length, LieOff off it at every row).</item>
/// <item><b>The proof</b> (<see cref="Proof"/>): every room a mover needs, for every kind against every kind.</item>
/// </list>
/// </summary>
public sealed partial class Town
{
    /// <summary>The drawing's room round a hull (cells, each side): two hulls keep twice this apart, a hull this off a bank.</summary>
    public const double Margin = 0.1;
    public const double QuayFace = 0.35, LieOff = 0.05;
    /// <summary>A boat at a berth lies alongside the quay's face, on its fenders: this far off it, straight.</summary>
    public const double QuayOff = 0.05;
    /// <summary>A hull must lie inside the banks (the drawing's bank check: no corner beyond the water's edge or the quay's
    /// face); in the proof's one number a bank counts as a hull lying Margin off: room to a bank + BankCount.</summary>
    public const double BankCount = Margin;
    /// <summary>The line hugs the far bank this far off it (a hull must stay inside the water; a little for the sampling).</summary>
    public const double FarOff = 0.08;
    public const double LineStep = 0.25, LineY0 = -4.0;
    public const int EaseRows = 8;
    /// <summary>Place codes: berth 0 and 1, post 0 (2), and the gate. A boat waiting for a berth lies at post 0 or, the
    /// second, at the gate (MaxBoats - 1 boats can wait).</summary>
    public const int PlaceGate = 3;
    public static int PlacePost(int k) => k == 0 ? 2 : PlaceGate;

    internal static double Len(int kind) => TownRulesRiver.BoatLength[kind];
    internal static double Beam(int kind) => TownRulesRiver.BoatHalfBeam[kind];

    // ---- banks ----

    public static double WestAt(RiverPlan rp, double y) => Edge(rp.West, y);
    public static double EastAt(RiverPlan rp, double y) => Edge(rp.East, y);
    private static double Edge(int[] e, double y)
    {
        int n = e.Length;
        double f = Math.Min(n - 1.0, Math.Max(0.0, y - 0.5));
        int i = (int)f, j = Math.Min(n - 1, i + 1); double u = f - i;
        return e[i] * (1 - u) + e[j] * u;
    }

    /// <summary>The near limit: the water's edge, or the quay's face along the quay (its 9 rows about the berths' middle).</summary>
    public static double NearAt(RiverPlan rp, double y) => WestAt(rp, y) + (InQuay(rp, y) ? QuayFace : 0);
    public static bool InQuay(RiverPlan rp, double y) { double c = (rp.BerthY[0] + rp.BerthY[1]) / 2; return y > c - 4.5 && y < c + 4.5; }

    /// <summary>The largest x a hull's middle may have at row y, turned to slope s (dx per row), so its far side touches the
    /// far bank (exact for the interpolated bank, sampled every tenth of its length).</summary>
    private static double FarX(RiverPlan rp, double y, double len, double b, double s)
    {
        double l = Math.Sqrt(1 + s * s), ux = s / l, uy = 1 / l, m = double.MaxValue;
        for (int k = 0; k <= 10; k++)
        {
            double t = -len / 2 + len * k / 10;
            m = Math.Min(m, EastAt(rp, y + t * uy - b * ux) - t * ux - b * uy);
        }
        return m;
    }

    /// <summary>The smallest x so its near side touches the near limit.</summary>
    private static double NearX(RiverPlan rp, double y, double len, double b, double s)
    {
        double l = Math.Sqrt(1 + s * s), ux = s / l, uy = 1 / l, m = double.MinValue;
        for (int k = 0; k <= 10; k++)
        {
            double t = -len / 2 + len * k / 10;
            m = Math.Max(m, NearAt(rp, y + t * uy + b * ux) - t * ux + b * uy);
        }
        return m;
    }

    // ---- the line ----

    /// <summary>The mover's line's x at row y for a boat of this kind.</summary>
    public static double LineAt(RiverPlan rp, int kind, double y)
    {
        var a = rp.LineX[kind];
        double f = Math.Min(a.Length - 1.0, Math.Max(0.0, (y - LineY0) / LineStep));
        int i = (int)f, j = Math.Min(a.Length - 1, i + 1); double u = f - i;
        return a[i] * (1 - u) + a[j] * u;
    }

    /// <summary>The heading of a hull on the line with its middle at row y (RiverPlan.LineS: the slope chosen for it there,
    /// dx per row; it may differ a little from the line's own direction: the hull crabs).</summary>
    public static void LineDir(RiverPlan rp, int kind, double y, out double ux, out double uy)
    {
        var a = rp.LineS[kind];
        double f = Math.Min(a.Length - 1.0, Math.Max(0.0, (y - LineY0) / LineStep));
        int i = (int)f, j = Math.Min(a.Length - 1, i + 1); double u = f - i;
        double sl = a[i] * (1 - u) + a[j] * u, l = Math.Sqrt(1 + sl * sl);
        ux = sl / l; uy = 1 / l;
    }

    /// <summary>Lays the line for both kinds. At each sample the hull's slope is the one (within 0.7 a row) that leaves it
    /// most room between the banks, smoothed over two rows: the hull lies along the water. Where boats lie its far side is
    /// FarOff off the far bank; elsewhere its middle is half way between the banks; the stretch's end eases over EaseRows.</summary>
    internal static void BuildLine(RiverPlan rp, double lieBottom, bool byPlaces = false)
    {
        int n = rp.West.Length, m = (int)Math.Ceiling((n + 8 - LineY0) / LineStep) + 1;
        rp.LieBottom = lieBottom;
        var lineX = new double[2][]; var lineS = new double[2][];
        for (int kind = 0; kind < 2; kind++)
        {
            double len = Len(kind), b = Beam(kind);
            var midS = new double[m];
            for (int i = 0; i < m; i++)
            {
                double y = LineY0 + i * LineStep, bestM = double.MinValue, bestP = double.MinValue;
                bool near = byPlaces && y <= lieBottom && NearPlace(rp, kind, y);
                for (int k = -35; k <= 35; k++)
                {
                    double sl = k * 0.02;
                    double far = FarX(rp, y, len, b, sl), width = far - NearX(rp, y, len, b, sl) - 1e-6 * Math.Abs(k);
                    if (!near) { if (width > bestM) { bestM = width; midS[i] = sl; } continue; }
                    // by a place: the slope that leaves the most room to the boats lying there, hard against the far bank
                    double l = Math.Sqrt(1 + sl * sl), r = Math.Min(PassRoomAt(rp, kind, far - FarOff, y, sl / l, 1 / l), width + 1e-6 * Math.Abs(k) - FarOff + BankCount) - 1e-6 * Math.Abs(k);
                    if (r > bestP) { bestP = r; midS[i] = sl; }
                }
            }
            var xs = new double[m]; var ss = new double[m];
            for (int i = 0; i < m; i++)
            {
                double y = LineY0 + i * LineStep;
                double w = y <= lieBottom ? 1 : y >= lieBottom + EaseRows ? 0 : Smooth(1 - (y - lieBottom) / EaseRows);
                double sm = 0;
                for (int d = -SmoothHalf; d <= SmoothHalf; d++) sm += midS[Math.Clamp(i + d, 0, m - 1)] / (2 * SmoothHalf + 1);
                double far = FarX(rp, y, len, b, sm), mid = (far + NearX(rp, y, len, b, sm)) / 2;
                xs[i] = mid + w * (Math.Max(mid, far - FarOff) - mid);
                ss[i] = sm;
            }
            lineX[kind] = xs; lineS[kind] = ss;
        }
        rp.LineX = lineX; rp.LineS = lineS;
    }

    /// <summary>Samples each side over which the line's slopes are averaged.</summary>
    public static int SmoothHalf = 2;

    /// <summary>A mover of this kind with its middle at row y passes a place where a boat can lie (it sails there only
    /// below the highest other place).</summary>
    private static bool NearPlace(RiverPlan rp, int kind, double y)
    {
        foreach (int p in Places(rp))
            for (int a = 0; a < 2; a++)
            {
                PlacePose(rp, p, a, out _, out double py, out _, out _);
                if (Math.Abs(py - y) < (Len(a) + Len(kind)) / 2 + 0.5 && y >= TopOther(rp, p, kind) - 1e-9) return true;
            }
        return false;
    }

    /// <summary>The highest row (middle) of a mover of this kind at any place but p.</summary>
    private static double TopOther(RiverPlan rp, int p, int kind)
    {
        double top = double.MaxValue;
        foreach (int q in Places(rp))
            if (q != p) { PlacePose(rp, q, kind, out _, out double qy, out _, out _); top = Math.Min(top, qy); }
        return top;
    }

    /// <summary>The room between a mover (this kind, at x, y on heading u) and the boats of either kind lying at the places
    /// it passes there.</summary>
    private static double PassRoomAt(RiverPlan rp, int kind, double x, double y, double ux, double uy)
    {
        double room = 1.0;
        foreach (int p in Places(rp))
        {
            if (y < TopOther(rp, p, kind) - 1e-9) continue;
            for (int a = 0; a < 2; a++)
            {
                PlacePose(rp, p, a, out double px, out double py, out double pux, out double puy);
                if (Math.Abs(py - y) >= (Len(a) + Len(kind)) / 2 + 0.5) continue;
                room = Math.Min(room, RigidRoom(px, py, pux, puy, Len(a) / 2, Beam(a), x, y, ux, uy, Len(kind) / 2, Beam(kind)));
            }
        }
        return room;
    }

    private static double Smooth(double u) => u * u * (3 - 2 * u);

    // ---- places ----

    /// <summary>Where a boat of this kind lies at a place (its middle) and the heading it lies on.</summary>
    public static void PlacePose(RiverPlan rp, int place, int kind, out double x, out double y, out double ux, out double uy)
    {
        double len = Len(kind), b = Beam(kind);
        if (place < 2)
        {
            y = rp.BerthY[place]; ux = 0; uy = 1;
            x = NearX(rp, y, len, b, 0) + QuayOff;
            return;
        }
        y = (place == PlaceGate ? rp.GateY : rp.WaitY[0]) + len / 2;
        double s = (NearAt(rp, y + len / 2) - NearAt(rp, y - len / 2)) / len, l = Math.Sqrt(1 + s * s);
        ux = s / l; uy = 1 / l;
        x = NearX(rp, y, len, b, s) + LieOff;
    }

    /// <summary>A hull moving sideways between the line (f 0) and a place (f 1) at the place's row: its middle and its
    /// heading turning from the line's to the place's as it goes.</summary>
    public static void SidePose(RiverPlan rp, int place, int kind, double f, out double x, out double y, out double ux, out double uy)
    {
        PlacePose(rp, place, kind, out double px, out y, out double pux, out double puy);
        LineDir(rp, kind, y, out double lux, out double luy);
        double lx = LineAt(rp, kind, y);
        x = lx + (px - lx) * f;
        double hx = lux + (pux - lux) * f, hy = luy + (puy - luy) * f, l = Math.Sqrt(hx * hx + hy * hy);
        ux = hx / l; uy = hy / l;
    }

    // ---- room ----

    /// <summary>The room each side between two rigid hulls (middle, unit heading, half length, half beam): the largest
    /// margin both could grow by without touching (negative: they overlap). Separating axes, exact.</summary>
    public static double RigidRoom(double ax, double ay, double aux, double auy, double ah, double aw,
                                   double bx, double by, double bux, double buy, double bh, double bw)
    {
        double dx = bx - ax, dy = by - ay, best = double.MinValue;
        for (int k = 0; k < 4; k++)
        {
            double nx, ny;
            switch (k) { case 0: nx = aux; ny = auy; break; case 1: nx = -auy; ny = aux; break; case 2: nx = bux; ny = buy; break; default: nx = -buy; ny = bux; break; }
            double pa = Math.Abs(aux * nx + auy * ny), qa = Math.Abs(-auy * nx + aux * ny);
            double pb = Math.Abs(bux * nx + buy * ny), qb = Math.Abs(-buy * nx + bux * ny);
            double sep = Math.Abs(dx * nx + dy * ny) - ah * pa - aw * qa - bh * pb - bw * qb;
            best = Math.Max(best, sep / (pa + qa + pb + qb));
        }
        return best;
    }

    /// <summary>Two rigid hulls, each grown by margin, overlap.</summary>
    public static bool RigidOverlap(double ax, double ay, double aux, double auy, double ah, double aw,
                                    double bx, double by, double bux, double buy, double bh, double bw, double margin)
        => RigidRoom(ax, ay, aux, auy, ah, aw, bx, by, bux, buy, bh, bw) < margin;

    /// <summary>How far inside the water a rigid hull lies (across the map; negative: in a bank or the quay), its outline
    /// sampled every tenth of its length.</summary>
    public static double BankRoom(RiverPlan rp, double x, double y, double ux, double uy, double h, double w)
    {
        double m = double.MaxValue;
        for (int k = 0; k <= 10; k++)
        {
            double t = -h + 2 * h * k / 10;
            for (int sd = -1; sd <= 1; sd += 2)
            {
                double px = x + t * ux - sd * w * uy, py = y + t * uy + sd * w * ux;
                m = Math.Min(m, Math.Min(px - NearAt(rp, py), EastAt(rp, py) - px));
            }
        }
        return m;
    }

    /// <summary>The room at a place: a boat of either kind lying there against a mover of either kind on the line past it
    /// and moving sideways to or from every other place; the lying hull and the movers coming to it inside the banks.
    /// The smallest, with what it is.</summary>
    public static double PlaceRoom(RiverPlan rp, int place, out string what, bool others = true, int lyingKinds = 3, int moverKinds = 3)
    {
        double room = double.MaxValue; what = "";
        for (int a = 0; a < 2; a++)
        {
            if ((lyingKinds & (1 << a)) == 0) continue;
            PlacePose(rp, place, a, out double px, out double py, out double pux, out double puy);
            double la = Len(a) / 2, ba = Beam(a);
            double bank = BankRoom(rp, px, py, pux, puy, la, ba) + BankCount;
            if (bank < room) { room = bank; what = $"{KindName(a)} lying there to the bank ({bank - BankCount:0.000} inside)"; }
            for (double f = 0; f <= 1.0001; f += 0.1)
            {
                SidePose(rp, place, a, f, out double sx, out double sy, out double sux, out double suy);
                double r = BankRoom(rp, sx, sy, sux, suy, la, ba) + BankCount;
                if (r < room) { room = r; what = $"{KindName(a)} moving sideways there to the bank ({r - BankCount:0.000} inside)"; }
            }
            for (int m = 0; m < 2; m++)
            {
                if ((moverKinds & (1 << m)) == 0) continue;
                double lm = Len(m) / 2, bm = Beam(m);
                // (a mover sails only below the highest other place it goes to or comes from)
                double topQ = TopOther(rp, place, m);
                for (double ly = Math.Max(py - la - lm - 0.5, topQ); ly <= py + la + lm + 0.5; ly += 0.1)
                {
                    LineDir(rp, m, ly, out double lux, out double luy);
                    double r = RigidRoom(px, py, pux, puy, la, ba, LineAt(rp, m, ly), ly, lux, luy, lm, bm);
                    if (r < room) { room = r; what = $"{KindName(m)} on the line at row {ly:0.0} past a {KindName(a)} lying there"; }
                }
                foreach (int q in Places(rp))
                {
                    if (q == place || !others) continue;
                    for (double f = 0; f <= 1.0001; f += 0.1)
                    {
                        SidePose(rp, q, m, f, out double sx, out double sy, out double sux, out double suy);
                        if (Math.Abs(sy - py) > la + lm + 1) break;
                        double r = RigidRoom(px, py, pux, puy, la, ba, sx, sy, sux, suy, lm, bm);
                        if (r < room) { room = r; what = $"{KindName(m)} moving sideways at {PlaceName(q)} past a {KindName(a)} lying there"; }
                    }
                }
            }
        }
        return room;
    }

    private static readonly int[] PlaceList = { 0, 1, 2, PlaceGate };
    /// <summary>The places a boat can need: both berths, post 0, the gate.</summary>
    public static int[] Places(RiverPlan rp) => PlaceList;
    public static string PlaceName(int p) => p < 2 ? $"berth {p}" : p == PlaceGate ? "the gate" : $"post {p - 2}";
    private static string KindName(int k) => k == 0 ? "rowboat" : "barge";

    /// <summary>How far inside the banks a hull of this kind on the line stays, its middle at every tenth of a row from the
    /// top of the reach to the map's last row; the smallest and its row.</summary>
    public static double LineBankRoom(RiverPlan rp, int kind, double from, out double at)
    {
        double room = double.MaxValue; at = 0;
        int n = rp.West.Length;
        for (double y = from; y <= n - 1; y += 0.1)
        {
            LineDir(rp, kind, y, out double ux, out double uy);
            double r = BankRoom(rp, LineAt(rp, kind, y), y, ux, uy, Len(kind) / 2, Beam(kind));
            if (r < room) { room = r; at = y; }
        }
        return room;
    }

    /// <summary>The static proof: the smallest room (each side; <see cref="Margin"/> needed) over every place a boat can
    /// need (<see cref="PlaceRoom"/>) and the line inside the banks for both kinds from the top of the reach down, and
    /// where it is.</summary>
    public static double Proof(RiverPlan rp, out string where)
    {
        double worst = double.MaxValue; where = "";
        foreach (int p in Places(rp))
        {
            double r = PlaceRoom(rp, p, out string w);
            if (r < worst) { worst = r; where = $"{PlaceName(p)}: {w}"; }
        }
        double top = rp.BerthY[0] - Len(1) / 2 - 3.0;
        for (int k = 0; k < 2; k++)
        {
            double r = LineBankRoom(rp, k, top, out double at) + BankCount;
            if (r < worst) { worst = r; where = $"{KindName(k)} on the line to the bank at row {at:0.0} ({r - BankCount:0.000} inside)"; }
        }
        return worst;
    }
}
