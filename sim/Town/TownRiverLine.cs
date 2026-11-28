using System;

namespace TideToll.Sim.Town;

/// <summary>
/// n6 round 9: the river's geometry for boats, worked out once with the plan (RiverPlan; the harbour pool is carved in
/// TownRiverHarbour.cs) and read by the traffic, the drawing and the tests. Hulls are rigid rectangles
/// (TownRulesRiver.BoatLength by twice BoatHalfBeam).
/// <list type="bullet">
/// <item><b>The banks</b>: each row's water edges (RiverPlan.West/East: the map's water and the pool), interpolated
/// between row middles; along the quay the near limit is the quay's face (<see cref="QuayFace"/> into the water).</item>
/// <item><b>The mover's line</b> (RiverPlan.LineX/LineS, per kind, every <see cref="LineStep"/> rows): the one boat under
/// way sails on it, both ways. Down to <see cref="RiverPlan.LieBottom"/> (where boats lie: the berths and post 0) the
/// hull's far side lies <see cref="FarOff"/> off the far bank; below, it eases over <see cref="EaseRows"/> rows onto the
/// water's own middle (the hull equally far from both banks). Laid off the real banks; the hull's heading is a slope
/// chosen per sample (by a place, the one leaving most room to the boats lying there; elsewhere the one leaving most room
/// between the banks), smoothed.</item>
/// <item><b>The places</b>: a berth (straight, <see cref="QuayOff"/> off the quay's face), post 0 (along the near bank's
/// chord over the hull's length, <see cref="LieOff"/> off it at every row).</item>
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
    /// <summary>A berth lies straight unless the bank along it runs aslant by more than this (cells a row).</summary>
    public const double QuaySlant = 0.3;
    /// <summary>A hull must lie inside the banks (the drawing's bank check: no corner beyond the water's edge or the quay's
    /// face); in the proof's one number a bank counts as a hull lying Margin off: room to a bank + BankCount.</summary>
    public const double BankCount = Margin;
    /// <summary>The line hugs the far bank this far off it (a hull must stay inside the water; a little for the sampling).</summary>
    public const double FarOff = 0.08;
    public const double LineStep = 0.25, LineY0 = -4.0;
    public const int EaseRows = 8;
    /// <summary>Place codes: berth 0 and 1, post 0 (2). A boat waiting for a berth lies at post 0 (an old save's other
    /// waiting slots are post 0 too).</summary>
    public const int PlacePost0 = 2;
    public static int PlacePost(int k) => PlacePost0;

    internal static double Len(int kind) => TownRulesRiver.BoatLength[kind];
    internal static double Beam(int kind) => TownRulesRiver.BoatHalfBeam[kind];

    // ---- banks ----

    /// <summary>The map's own water edges of row y (first water cell; one past the last).</summary>
    internal static int WestOf(MapData map, int y) { int n = map.Size; for (int x = 0; x < n; x++) if (map.Water[y * n + x] != 0) return x; return n / 2; }
    internal static int EastOf(MapData map, int y) { int n = map.Size; for (int x = n - 1; x >= 0; x--) if (map.Water[y * n + x] != 0) return x + 1; return n / 2 + 1; }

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

    /// <summary>Lays the line for both kinds. At each sample the hull's slope is the one (within 1.2 a row) that leaves it
    /// most room between the banks (by a place, most room to the boats lying there), smoothed over a row: the hull lies
    /// along the water. Where boats lie its far side is FarOff off the far bank; elsewhere its middle is half way between
    /// the banks; the stretch's end eases over EaseRows. Last, a sample whose hull comes within BankKeep of a bank is moved
    /// off it. Only the samples about rows from..to are laid again when the line exists.</summary>
    internal static void BuildLine(RiverPlan rp, double lieBottom, bool byPlaces = false, double from = double.MinValue, double to = double.MaxValue)
    {
        int n = rp.West.Length, m = (int)Math.Ceiling((n + 8 - LineY0) / LineStep) + 1;
        rp.LieBottom = lieBottom;
        bool all = rp.LineX.Length != 2 || rp.LineX[0].Length != m;
        if (all) { rp.LineX = new[] { new double[m], new double[m] }; rp.LineS = new[] { new double[m], new double[m] }; rp.LineRaw = new[] { new double[m], new double[m] }; }
        int i0 = all ? 0 : Math.Max(0, (int)Math.Floor((from - 4 - LineY0) / LineStep)), i1 = all ? m - 1 : Math.Min(m - 1, (int)Math.Ceiling((to + 4 - LineY0) / LineStep));
        // the places' poses (place, lying kind) and the highest other place for each mover kind, once
        var places = Places(rp);
        var pose = new double[places.Length * 2 * 4]; var topQ = new double[places.Length * 2];
        for (int q = 0; q < places.Length; q++)
            for (int a = 0; a < 2; a++)
            {
                PlacePose(rp, places[q], a, out pose[(q * 2 + a) * 4], out pose[(q * 2 + a) * 4 + 1], out pose[(q * 2 + a) * 4 + 2], out pose[(q * 2 + a) * 4 + 3]);
                topQ[q * 2 + a] = TopOther(rp, places[q], a);
            }
        for (int kind = 0; kind < 2; kind++)
        {
            double len = Len(kind), b = Beam(kind);
            var midS = rp.LineRaw[kind];
            for (int i = i0; i <= i1; i++)
            {
                double y = LineY0 + i * LineStep;
                bool near = false;
                if (byPlaces && y <= lieBottom)
                    for (int q = 0; q < places.Length; q++) for (int a = 0; a < 2; a++)
                        if (Math.Abs(pose[(q * 2 + a) * 4 + 1] - y) < (Len(a) + len) / 2 + 0.5 && y >= topQ[q * 2 + kind] - 1e-9) near = true;
                double best = double.MinValue, bs = 0, corridor = 0;
                for (int pass = 0; pass < (near ? 5 : 3); pass++)
                {
                    // (passes 0 to 2: the corridor's slope, most room between the banks; by a place, passes 3 and 4 look
                    // within 0.24 of it for the most room to the boats lying there)
                    bool byPlace = pass >= 3;
                    if (pass == 3) { corridor = bs; best = double.MinValue; }
                    double c = bs;
                    for (int k = pass == 0 ? -15 : pass == 3 ? -6 : -1; k <= (pass == 0 ? 15 : pass == 3 ? 6 : 1); k++)
                    {
                        double sl = pass == 0 ? k * 0.08 : pass == 3 ? corridor + k * 0.04 : c + k * (pass == 1 ? 0.04 : 0.02);
                        if (pass != 0 && pass != 3 && k == 0) continue;
                        double far = FarX(rp, y, len, b, sl), width = far - NearX(rp, y, len, b, sl), r = width;
                        if (byPlace)
                        {
                            // by a place: the slope that leaves the most room to the boats lying there, hard against the far bank
                            double l = Math.Sqrt(1 + sl * sl), ux = sl / l, uy = 1 / l, x = far - FarOff, room = width - FarOff + BankCount;
                            for (int q = 0; q < places.Length; q++)
                            {
                                if (y < topQ[q * 2 + kind] - 1e-9) continue;
                                for (int a = 0; a < 2; a++)
                                {
                                    int o = (q * 2 + a) * 4;
                                    if (Math.Abs(pose[o + 1] - y) >= (Len(a) + len) / 2 + 0.5) continue;
                                    room = Math.Min(room, RigidRoom(pose[o], pose[o + 1], pose[o + 2], pose[o + 3], Len(a) / 2, Beam(a), x, y, ux, uy, len / 2, b));
                                }
                            }
                            r = room;
                        }
                        r -= 1e-6 * Math.Abs(sl);
                        if (r > best) { best = r; bs = sl; }
                    }
                }
                midS[i] = bs;
            }
            var xs = rp.LineX[kind]; var ss = rp.LineS[kind];
            for (int i = Math.Max(0, i0 - SmoothHalf); i <= Math.Min(m - 1, i1 + SmoothHalf); i++)
            {
                double y = LineY0 + i * LineStep;
                double w = y <= lieBottom ? 1 : y >= lieBottom + EaseRows ? 0 : Smooth(1 - (y - lieBottom) / EaseRows);
                double sm = 0;
                for (int d = -SmoothHalf; d <= SmoothHalf; d++) sm += midS[Math.Clamp(i + d, 0, m - 1)] / (2 * SmoothHalf + 1);
                double far = FarX(rp, y, len, b, sm), near = NearX(rp, y, len, b, sm), mid = (far + near) / 2;
                double x = mid + w * (Math.Max(mid, far - FarOff) - mid);
                // (kept off both banks: the smoothed slope can bring a corner nearer than the sample's own)
                if (x > far - BankKeep) x = Math.Max(mid, far - BankKeep);
                if (x < near + BankKeep) x = Math.Min(mid, near + BankKeep);
                xs[i] = x;
                ss[i] = sm;
            }
            // Between samples the hull is interpolated: where it comes within BankKeep / 2 of a bank, both samples move off.
            for (int pass = 0; pass < 4; pass++)
                for (int i = Math.Max(0, i0 - SmoothHalf); i < Math.Min(m - 1, i1 + SmoothHalf); i++)
                    for (int f = 1; f <= 3; f++)
                    {
                        double y = LineY0 + (i + f / 4.0) * LineStep;
                        LineDir(rp, kind, y, out double ux, out double uy);
                        SideRooms(rp, LineAt(rp, kind, y), y, ux, uy, len / 2, b, out double rn, out double rf);
                        double d = 0;
                        if (rf < BankKeep / 2) d = -(BankKeep / 2 - rf);
                        else if (rn < BankKeep / 2) d = BankKeep / 2 - rn;
                        if (d != 0) { xs[i] += d; xs[i + 1] += d; }
                    }
        }
    }

    /// <summary>The line's last pass, once a plan's line is laid: every hundredth of a row from the top of the map to its
    /// edge, a hull of either kind on the line keeps BankKeep / 2 inside both banks (the proof samples every tenth of a
    /// row; between the line's own samples the hull can dip); where it does not, the two samples about it move off the
    /// bank by what is short, until none is.</summary>
    internal static void KeepLineInWater(RiverPlan rp)
    {
        int n = rp.West.Length;
        for (int kind = 0; kind < 2; kind++)
        {
            double len = Len(kind), b = Beam(kind);
            var xs = rp.LineX[kind];
            for (int pass = 0; pass < 12; pass++)
            {
                bool moved = false;
                for (double y = 0; y <= n; y += 0.01)
                {
                    LineDir(rp, kind, y, out double ux, out double uy);
                    SideRooms(rp, LineAt(rp, kind, y), y, ux, uy, len / 2, b, out double rn, out double rf);
                    double d = 0, keep = BankKeep / 2;
                    if (rf < keep) d = -(keep - rf) - 0.002;
                    else if (rn < keep) d = keep - rn + 0.002;
                    if (d == 0) continue;
                    double f = (y - LineY0) / LineStep;
                    int i = Math.Clamp((int)f, 0, xs.Length - 2);
                    xs[i] += d; xs[i + 1] += d;
                    moved = true;
                }
                if (!moved) break;
            }
        }
    }

    /// <summary>How far inside the near and the far bank a rigid hull lies (across the map).</summary>
    private static void SideRooms(RiverPlan rp, double x, double y, double ux, double uy, double h, double w, out double near, out double far)
    {
        near = far = double.MaxValue;
        for (int k = 0; k <= 10; k++)
        {
            double t = -h + 2 * h * k / 10;
            for (int sd = -1; sd <= 1; sd += 2)
            {
                double px = x + t * ux - sd * w * uy, py = y + t * uy + sd * w * ux;
                near = Math.Min(near, px - NearAt(rp, py)); far = Math.Min(far, EastAt(rp, py) - px);
            }
        }
    }

    /// <summary>The line's hull keeps at least this inside both banks at each sample (between samples the proof checks).</summary>
    public const double BankKeep = 0.06;

    /// <summary>Samples each side over which the line's slopes are averaged.</summary>
    public static int SmoothHalf = 2;

    /// <summary>The highest row (middle) of a mover of this kind at any place but p.</summary>
    private static double TopOther(RiverPlan rp, int p, int kind)
    {
        double top = double.MaxValue;
        foreach (int q in Places(rp))
            if (q != p) { PlacePose(rp, q, kind, out _, out double qy, out _, out _); top = Math.Min(top, qy); }
        return top;
    }

    private static double Smooth(double u) => u * u * (3 - 2 * u);

    // ---- places ----

    /// <summary>Where a boat of this kind lies at a place (its middle) and the heading it lies on.</summary>
    public static void PlacePose(RiverPlan rp, int place, int kind, out double x, out double y, out double ux, out double uy)
    {
        double len = Len(kind), b = Beam(kind);
        if (place < 2)
        {
            // straight along the quay; where the bank runs aslant (more than QuaySlant a row over a barge's length) the
            // quay's face follows its chord, berth by berth
            y = rp.BerthY[place];
            double lb = Len(1), qs = (WestAt(rp, y + lb / 2) - WestAt(rp, y - lb / 2)) / lb;
            if (Math.Abs(qs) <= QuaySlant) qs = 0;
            double ql = Math.Sqrt(1 + qs * qs);
            ux = qs / ql; uy = 1 / ql;
            x = NearX(rp, y, len, b, qs) + QuayOff;
            return;
        }
        y = rp.WaitY[0] + len / 2;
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
                // (a map whose berths work as a stack: nobody passes a boat lying at the lower berth, nor moves at the upper)
                bool stackLower = rp.Stack && place == 1;
                for (double ly = Math.Max(py - la - lm - 0.5, topQ); !stackLower && ly <= py + la + lm + 0.5; ly += 0.1)
                {
                    LineDir(rp, m, ly, out double lux, out double luy);
                    double r = RigidRoom(px, py, pux, puy, la, ba, LineAt(rp, m, ly), ly, lux, luy, lm, bm);
                    if (r < room) { room = r; what = $"{KindName(m)} on the line at row {ly:0.0} past a {KindName(a)} lying there"; }
                }
                foreach (int q in Places(rp))
                {
                    if (q == place || !others || stackLower && q == 0) continue;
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

    private static readonly int[] PlaceList = { 0, 1, PlacePost0 };
    /// <summary>The places a boat can lie: both berths and post 0.</summary>
    public static int[] Places(RiverPlan rp) => PlaceList;
    public static string PlaceName(int p) => p < 2 ? $"berth {p}" : "post 0";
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

    /// <summary>The proof of a Solo map (one boat on the map at a time): only a lone hull of either kind against the banks
    /// and the quay's face: lying at each place, moving sideways to it, and on the line from the top of the reach down.
    /// In the proof's one number (bank room + BankCount; Margin needed).</summary>
    public static double ProofSolo(RiverPlan rp, out string where)
    {
        double worst = double.MaxValue; where = "";
        foreach (int p in Places(rp))
            for (int a = 0; a < 2; a++)
            {
                PlacePose(rp, p, a, out double px, out double py, out double pux, out double puy);
                double r = BankRoom(rp, px, py, pux, puy, Len(a) / 2, Beam(a)) + BankCount;
                if (r < worst) { worst = r; where = $"{KindName(a)} lying at {PlaceName(p)}"; }
                for (double f = 0; f <= 1.0001; f += 0.1)
                {
                    SidePose(rp, p, a, f, out double sx, out double sy, out double sux, out double suy);
                    r = BankRoom(rp, sx, sy, sux, suy, Len(a) / 2, Beam(a)) + BankCount;
                    if (r < worst) { worst = r; where = $"{KindName(a)} moving sideways at {PlaceName(p)}"; }
                }
            }
        double top = rp.BerthY[0] - Len(1) / 2 - 3.0;
        for (int k = 0; k < 2; k++)
        {
            double r = LineBankRoom(rp, k, top, out double at) + BankCount;
            if (r < worst) { worst = r; where = $"{KindName(k)} on the line at row {at:0.0}"; }
        }
        return worst;
    }

    /// <summary>The proof of the plan's own level (Whole and Stack: Proof; Solo: ProofSolo).</summary>
    public static double ProofOfLevel(RiverPlan rp, out string where) => rp.Level == RiverLevel.Solo ? ProofSolo(rp, out where) : Proof(rp, out where);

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
