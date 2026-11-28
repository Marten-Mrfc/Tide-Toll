using System;
using System.Collections.Generic;

namespace TideToll.Sim.Town;

/// <summary>
/// n6 round 9: the landing's harbour, laid once with the river plan (a function of the seed; the same on every load).
/// <para>The map's water is a grid of cells (MapData.Water), which the first age walks on and never changes. The plan keeps
/// each row's water edges (RiverPlan.West/East, first and one past the last water cell) and the cells it adds as water
/// (RiverPlan.Pool, one byte a cell): the <b>harbour pool</b>. Where the proof needs room beside a place where a boat lies
/// (the two berths, post 0) the far bank (opposite the quay) is moved out by whole cells, the fewest that make the proof
/// pass there, at most <see cref="PoolMax"/> a row; along the stretch its steps are straightened (each row's edge is the
/// furthest edge within <c>k</c> rows); its ends ease back to the river's own edge a cell a row. A cell that carries
/// anything (a plot or building of either age, a road or a lane of the river plan within PathR of its curve, a river point, a
/// crossing's row and the rows each side) is never turned to water: the carve stops there.</para>
/// <para>If even the largest pool leaves the lower berth short, the map's berths work as a stack
/// (<see cref="RiverPlan.Stack"/>, TownRiverBoats.cs): nobody passes a boat lying at the lower berth.</para>
/// </summary>
public static class TownRiverHarbour
{
    public const int PoolMax = 2;
    /// <summary>A pool (or a post's row) is taken only with this much room over the margin: the line's last pass
    /// (Town.KeepLineInWater) may move it a few thousandths toward the boats lying there.</summary>
    public const double Slack = 0.01;
    /// <summary>A road, lane or point takes every cell within this of its curve (the cells it passes through and the edge
    /// of its worn band).</summary>
    public const double PathR = 0.75;
    /// <summary>How many rows below its first row post 0 may be chosen.</summary>
    public static double PostWindow = 10;

    public static void Lay(RiverPlan rp, TownPlan tp)
    {
        var map = tp.Map;
        int n = map.Size, yL = rp.LandingRow;
        rp.West = new int[n]; rp.East = new int[n]; rp.Pool = new byte[n * n];
        for (int y = 0; y < n; y++) { rp.West[y] = Town.WestOf(map, y); rp.East[y] = Town.EastOf(map, y); }
        var river = (int[])rp.East.Clone();
        var taken = Taken(rp, tp);
        double barge = TownRulesRiver.BoatLength[1];
        // The berths a barge's length and a gap apart about the quay's middle (yL + 1), so two barges lie bow to stern.
        for (int k = 0; k < 2; k++) { rp.BerthY[k] = yL + 1.0 + (k == 0 ? -2.25 : 2.25); rp.BerthX[k] = rp.West[(int)Math.Floor(rp.BerthY[k])] + 1.0; }
        int[] clear = { rp.FordRow, rp.FerryRow, rp.FootRow, rp.DrawRow };
        double PostClear(double top)
        {
            for (int pass = 0; pass < 4; pass++)
                foreach (int r in clear) if (r + 1.3 > top && r - 0.3 < top + barge) top = r + 1.3;
            return top;
        }
        // (post 0's bow DrawApproach rows and a little below the drawbridge's passage, DrawRow + 1.8: a boat lying there
        // for its turn does not keep villagers off the bridge)
        double post = PostClear(Math.Max(yL + 6.8, rp.DrawRow + 1.85 + TownRulesRiver.DrawApproach));
        double lowest = n - 1.0 - barge;
        rp.WaitY[0] = rp.WaitY[1] = rp.WaitY[2] = Math.Min(post, lowest);
        Town.BuildLine(rp, LieBottom(rp), true);
        // The quay's pool (both berths), then post 0's (the first row within the window where a pool makes it pass).
        int qa = (int)Math.Floor(rp.BerthY[0] - barge / 2) - 1, qb = (int)Math.Ceiling(rp.BerthY[1] + barge / 2) + 1;
        bool quayOk = Carve(rp, river, taken, qa, qb, new[] { 0, 1 }, out rp.PoolQuay);
        double best = rp.WaitY[0], bestRoom = double.MinValue; int bestK = -1;
        for (double p = Math.Min(post, lowest); p <= Math.Min(post + PostWindow, lowest) + 1e-9; p = PostClear(p + 0.5))
        {
            rp.WaitY[0] = rp.WaitY[1] = rp.WaitY[2] = p;
            Town.BuildLine(rp, LieBottom(rp), true, qa, n);
            int pa = (int)Math.Floor(p) - 1, pb = (int)Math.Ceiling(p + barge) + 1;
            if (Carve(rp, river, taken, pa, pb, new[] { Town.PlacePost0 }, out int cells)) { best = p; bestK = cells; bestRoom = double.MaxValue; break; }
            double room = Town.PlaceRoom(rp, Town.PlacePost0, out _);
            if (room > bestRoom) { bestRoom = room; best = p; }
            Uncarve(rp, river, pa - 4, pb + 4, qb + 4);
        }
        if (bestK < 0)
        {
            rp.WaitY[0] = rp.WaitY[1] = rp.WaitY[2] = best;
            Town.BuildLine(rp, LieBottom(rp), true, qa, n);
            int pa = (int)Math.Floor(best) - 1, pb = (int)Math.Ceiling(best + barge) + 1;
            Carve(rp, river, taken, pa, pb, new[] { Town.PlacePost0 }, out bestK);
        }
        rp.PoolPost = bestK;
        // the landing stretch's lower end: half a row below post 0's barge, or below a crossing's row a boat waiting there
        // for its turn would lie on
        rp.StretchEnd = PostClear(rp.WaitY[0] + barge + 0.5);
        Town.BuildLine(rp, LieBottom(rp), true);
        Town.KeepLineInWater(rp);
        rp.Stack = !quayOk && Town.PlaceRoom(rp, 1, out _) < Town.Margin - 1e-9;
        // The plan's level: whole (the rule as it is), stack (the berths as a stack), or solo (one boat on the map at a
        // time: only a lone hull against the banks and the quay must hold) where the proof fails beyond what the stack
        // covers. From the seed alone, so a town saved before gets the same.
        rp.Level = Town.Proof(rp, out _) >= Town.Margin - 1e-9 ? (rp.Stack ? RiverLevel.Stack : RiverLevel.Whole) : RiverLevel.Solo;
    }

    /// <summary>The line hugs the far bank down to a barge and a half below post 0's barge.</summary>
    public static double LieBottom(RiverPlan rp) => rp.WaitY[0] + 2.5 * TownRulesRiver.BoatLength[1] + 1.0;

    /// <summary>Tries pools over rows a..b from the smallest (cells carved) up; keeps the first where every place given
    /// passes (true), else the roomiest (false). cells: how many were carved.</summary>
    private static bool Carve(RiverPlan rp, int[] river, bool[] taken, int a, int b, int[] places, out int cells)
    {
        int n = rp.West.Length;
        var tries = new List<(int Cells, int K, int W)>();
        for (int k = 0; k <= 6; k++)
            for (int w = 0; w <= PoolMax; w++)
            {
                int c = Shape(rp, river, taken, a, b, k, w, false);
                bool dup = false;
                foreach (var t in tries) if (t.Cells == c && c == 0) dup = true;
                if (!dup) tries.Add((c, k, w));
            }
        tries.Sort((x, y) => x.Cells != y.Cells ? x.Cells.CompareTo(y.Cells) : x.K != y.K ? x.K.CompareTo(y.K) : x.W.CompareTo(y.W));
        (int Cells, int K, int W) bestT = (0, 0, 0); double bestRoom = double.MinValue;
        foreach (var t in tries)
        {
            Shape(rp, river, taken, a, b, t.K, t.W, true);
            Town.BuildLine(rp, LieBottom(rp), true, a - 6, b + 6);
            double room = double.MaxValue;
            foreach (int p in places) room = Math.Min(room, Town.PlaceRoom(rp, p, out _));
            if (room >= Town.Margin + Slack) { cells = t.Cells; return true; }
            if (room > bestRoom) { bestRoom = room; bestT = t; }
        }
        Shape(rp, river, taken, a, b, bestT.K, bestT.W, true);
        Town.BuildLine(rp, LieBottom(rp), true, a - 6, b + 6);
        cells = bestT.Cells;
        return false;
    }

    /// <summary>The pool over rows a..b straightened over k rows and w cells wide (at most PoolMax past the river's edge a
    /// row), easing back a cell a row past each end; stops at a taken cell. Writes it (apply) or only counts its cells.
    /// (Stretches lie further apart than their eases.)</summary>
    private static int Shape(RiverPlan rp, int[] river, bool[] taken, int a, int b, int k, int w, bool apply)
    {
        int n = rp.West.Length, cells = 0;
        int lo = Math.Max(0, a - PoolMax), hi = Math.Min(n - 1, b + PoolMax);
        for (int y = lo; y <= hi; y++)
        {
            int target;
            if (y >= a && y <= b)
            {
                target = river[y];
                for (int d = -k; d <= k; d++) { int r = y + d; if (r >= a && r <= b && r >= 0 && r < n) target = Math.Max(target, river[r]); }
                target += w;
            }
            else
            {
                int end = y < a ? a : b, dist = Math.Abs(y - end);
                int t = river[Math.Clamp(end, 0, n - 1)];
                for (int d = -k; d <= k; d++) { int r = end + d; if (r >= a && r <= b && r >= 0 && r < n) t = Math.Max(t, river[r]); }
                target = t + w - dist;
            }
            target = Math.Min(target, river[y] + PoolMax);
            int edge = river[y];
            while (edge < target && edge < n && !taken[y * n + edge]) edge++;
            if (apply)
            {
                for (int x = river[y]; x < n; x++) rp.Pool[y * n + x] = (byte)(x < edge ? 1 : 0);
                rp.East[y] = edge;
            }
            cells += edge - river[y];
        }
        return cells;
    }

    private static void Uncarve(RiverPlan rp, int[] river, int a, int b, int keepAbove)
    {
        int n = rp.West.Length;
        for (int y = Math.Max(Math.Max(0, a), keepAbove); y <= Math.Min(n - 1, b); y++)
        {
            for (int x = river[y]; x < n; x++) rp.Pool[y * n + x] = 0;
            rp.East[y] = river[y];
        }
    }

    /// <summary>Cells that carry something (never turned to water).</summary>
    public static bool[] Taken(RiverPlan rp, TownPlan tp)
    {
        var map = tp.Map; int n = map.Size;
        var t = new bool[n * n];
        void Cell(int x, int y) { if (x >= 0 && y >= 0 && x < n && y < n) t[y * n + x] = true; }
        void Rect(int x0, int y0, int w, int h) { for (int y = y0; y < y0 + h; y++) for (int x = x0; x < x0 + w; x++) Cell(x, y); }
        void Disc(double cx, double cy, double r)
        {
            for (int y = (int)Math.Floor(cy - r); y <= (int)Math.Ceiling(cy + r); y++)
                for (int x = (int)Math.Floor(cx - r); x <= (int)Math.Ceiling(cx + r); x++)
                    if ((x + 0.5 - cx) * (x + 0.5 - cx) + (y + 0.5 - cy) * (y + 0.5 - cy) <= r * r) Cell(x, y);
        }
        void Line(double[] px, double[] py)
        {
            for (int i = 0; i < px.Length; i++)
            {
                Disc(px[i], py[i], PathR);
                if (i > 0) { int s = (int)Math.Ceiling(Math.Sqrt((px[i] - px[i - 1]) * (px[i] - px[i - 1]) + (py[i] - py[i - 1]) * (py[i] - py[i - 1])) * 4); for (int j = 1; j < s; j++) Disc(px[i - 1] + (px[i] - px[i - 1]) * j / s, py[i - 1] + (py[i] - py[i - 1]) * j / s, PathR); }
            }
        }
        for (int i = 0; i < n * n; i++) if (map.Footprint[i] != 0 || map.Ford[i] != 0) t[i] = true;
        foreach (var p in tp.Plots) Rect(p.X, p.Y, p.W, p.H);
        foreach (var nd in tp.Nodes) Disc(nd.X + 0.5, nd.Y + 0.5, PathR);
        foreach (var r in tp.Roads) Line(r.Px, r.Py);
        foreach (var p in rp.Plots) Rect(p.X, p.Y, p.W, p.H);
        foreach (var l in rp.Links) Line(l.Px, l.Py);
        for (int i = 0; i < rp.Px.Length; i++) Disc(rp.Px[i], rp.Py[i], PathR);
        foreach (int row in new[] { rp.DrawRow, rp.FootRow, rp.FerryRow, rp.FordRow })
            for (int y = row - 1; y <= row + 1; y++) for (int x = 0; x < n; x++) Cell(x, y);
        return t;
    }
}
