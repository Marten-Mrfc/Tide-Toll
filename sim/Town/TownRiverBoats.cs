using System;

namespace TideToll.Sim.Town;

/// <summary>
/// n6 rounds 5 to 7: the boats' traffic. The simulation is the only place where a boat waits; the drawing shows it,
/// smoothed. Round 7's rule: <b>at most one boat is under way on the whole river</b> (<see cref="RiverState.ReachHolder"/>,
/// the river's right of way); every other boat lies at its berth or its post, out of the way. A boat that wants to move
/// (out from its berth or post, from a post to a berth) takes the right of way when it is free and the place it goes to
/// is clear; a new boat comes onto the map only when it can take it at once (the river free, its place clear), so no boat
/// ever waits in the river. Order: going out before coming in, then the lower boat number.
/// <list type="bullet">
/// <item>A boat is a rigid hull (TownRulesRiver.BoatLength rows, BoatHalfBeam each side) with way on it (Speed, gathered
/// at BoatAccel, lost at BoatBrake). Under way it keeps to one line (<see cref="LineAt"/>): the river's smoothed middle,
/// easing over to the far side along the stretch where boats lie; it moves sideways only standing, between the line and
/// its berth or post.</item>
/// <item>The drawbridge: the mover stops with its leading end short of the leaf until the leaf is fully up; the leaf stays
/// up while a hull is in the passage (BoatNearDraw), and walkers are kept off meanwhile.</item>
/// </list>
/// The places and the line are chosen so that the mover, of either kind, clears a boat of either kind lying at any berth
/// or post, and both banks, as rigid hulls with the drawing's margin (<see cref="PlaceRoom"/>; proved in
/// TownBoatTrafficTests). By index over the fixed array of boats; no allocation.
/// </summary>
public sealed partial class Town
{
    internal static double BoatLen(BoatState b) => TownRulesRiver.BoatLength[(int)b.Kind];
    internal static double BoatBeam(BoatState b) => TownRulesRiver.BoatHalfBeam[(int)b.Kind];

    /// <summary>Rows of the drawbridge's passage: the leaf's footprint and a margin each side (the drawn deck).</summary>
    public double PassTop => RiverPlan!.DrawRow - 0.8;
    public double PassBottom => RiverPlan!.DrawRow + 1.8;

    // ---- Geometry (static: the plan's own numbers; the drawing computes the same) ----

    public static double At(double[] a, double y)
    {
        int n = a.Length;
        double f = Math.Min(n - 1.0, Math.Max(0.0, y - 0.5));
        int i = (int)f, j = Math.Min(n - 1, i + 1); double u = f - i;
        return a[i] * (1 - u) + a[j] * u;
    }

    private static double Smooth(double u) { u = Math.Min(1.0, Math.Max(0.0, u)); return u * u * (3 - 2 * u); }

    /// <summary>1 along the stretch where boats lie (the berths and the posts), easing over 5 rows each end.</summary>
    public static double LieAt(RiverPlan rp, double y) => Smooth((y - (rp.LieTop - 5.0)) / 5.0) * (1 - Smooth((y - rp.LieBottom) / 5.0));

    /// <summary>The mover's line at row y for a hull of this half beam: the smoothed middle, over to the far side (its far
    /// edge 0.25 off the nearest far bank over a barge's length) where boats lie.</summary>
    public static double LineAt(RiverPlan rp, double y, double beam)
    {
        double mid = At(rp.MidX, y);
        double far = double.MaxValue;
        for (int d = -4; d <= 4; d++) far = Math.Min(far, At(rp.EastX, y + d * 2.1 / 4));
        far = Math.Min(far - beam - 0.12, mid + 1.5);
        return mid + Math.Max(0, far - mid) * LieAt(rp, y);
    }

    /// <summary>The unit direction of a hull of this length lying on the line at row y.</summary>
    public static void LineDir(RiverPlan rp, double y, double len, double beam, out double ux, out double uy)
    {
        double dx = LineAt(rp, y + len / 2, beam) - LineAt(rp, y - len / 2, beam), l = Math.Sqrt(dx * dx + len * len);
        ux = dx / l; uy = len / l;
    }

    /// <summary>Where a boat of this kind lies at a berth (k) or a post (slot): its middle, turned along the near bank (the
    /// bank's chord over its length), its near side the quay's face (a berth) or 0.14 off the bank (a post) at every row.</summary>
    public static void PlaceAt(RiverPlan rp, int berth, int slot, double len, double beam, out double x, out double y)
    {
        y = berth >= 0 ? rp.BerthY[berth] : rp.WaitY[Math.Max(0, slot)] + len / 2;
        PlaceDir(rp, y, len, out double ux, out double uy);
        double s = ux / uy, m = double.MinValue, h = len / 2;
        for (int d = -5; d <= 5; d++) { double dy = d * h / 5; m = Math.Max(m, At(rp.WestX, y + dy) - s * dy); }
        x = m + (berth >= 0 ? 0.35 : 0) + beam / uy + 0.14;
    }

    /// <summary>The direction a boat lying with its middle at row y lies in: along the near bank's chord over its length.</summary>
    public static void PlaceDir(RiverPlan rp, double y, double len, out double ux, out double uy)
    {
        double dx = At(rp.WestX, y + len / 2) - At(rp.WestX, y - len / 2), l = Math.Sqrt(dx * dx + len * len);
        ux = dx / l; uy = len / l;
    }

    /// <summary>Two rigid hulls (middle, unit direction along the length, half length, half beam, each grown by margin)
    /// overlap: separating axes.</summary>
    public static bool RigidOverlap(double ax, double ay, double aux, double auy, double ah, double aw,
                                    double bx, double by, double bux, double buy, double bh, double bw, double margin)
    {
        ah += margin; aw += margin; bh += margin; bw += margin;
        double dx = bx - ax, dy = by - ay;
        for (int k = 0; k < 4; k++)
        {
            double nx, ny;
            switch (k) { case 0: nx = aux; ny = auy; break; case 1: nx = -auy; ny = aux; break; case 2: nx = bux; ny = buy; break; default: nx = -buy; ny = bux; break; }
            double ra = ah * Math.Abs(aux * nx + auy * ny) + aw * Math.Abs(-auy * nx + aux * ny);
            double rb = bh * Math.Abs(bux * nx + buy * ny) + bw * Math.Abs(-buy * nx + bux * ny);
            if (Math.Abs(dx * nx + dy * ny) >= ra + rb) return false;
        }
        return true;
    }

    /// <summary>The room (each side, at most 0.1: the drawing's margin) a boat of either kind lying at a berth or post
    /// keeps from a mover of either kind passing on its line, at the worst row they share.</summary>
    public static double PlaceRoom(RiverPlan rp, int berth, int slot)
    {
        double room = 0.1;
        for (int a = 0; a < 2; a++)
        {
            double la = TownRulesRiver.BoatLength[a], ba = TownRulesRiver.BoatHalfBeam[a];
            PlaceAt(rp, berth, slot, la, ba, out double px, out double py);
            PlaceDir(rp, py, la, out double pux, out double puy);
            for (int m = 0; m < 2; m++)
            {
                double lm = TownRulesRiver.BoatLength[m], bm = TownRulesRiver.BoatHalfBeam[m];
                for (double ly = py - (la + lm) / 2 - 0.5; ly <= py + (la + lm) / 2 + 0.5; ly += 0.25)
                {
                    LineDir(rp, ly, lm, bm, out double ux, out double uy);
                    double mx = LineAt(rp, ly, bm), g = 0.1;
                    while (g > -1.0 && RigidOverlap(px, py, pux, puy, la / 2, ba, mx, ly, ux, uy, lm / 2, bm, g)) g -= 0.05;
                    room = Math.Min(room, g);
                }
            }
        }
        return room;
    }

    // ---- The boat's place and the right of way ----

    private void Spot(BoatState b, out double x, out double y) => PlaceAt(RiverPlan!, b.Berth, b.WaitSlot, BoatLen(b), BoatBeam(b), out x, out y);

    /// <summary>For tests: the direction boat b's rigid hull lies in: along the line when it is on it, else straight
    /// up-river (lying at a place, or moving sideways).</summary>
    public void HullDir(BoatState b, out double ux, out double uy)
    {
        var rp = RiverPlan!;
        double line = LineAt(rp, b.Y, BoatBeam(b));
        LineDir(rp, b.Y, BoatLen(b), BoatBeam(b), out double lx, out double ly);
        if (Math.Abs(b.X - line) < 1e-9) { ux = lx; uy = ly; return; }
        // off the line: turning from the line's heading to its place's (along the bank) as it moves sideways to it
        Spot(b, out double sx, out double sy);
        PlaceDir(rp, sy, BoatLen(b), out double px, out double py);
        double f = Math.Abs(line - sx) < 1e-9 ? 0 : Math.Clamp((b.X - sx) / (line - sx), 0, 1);
        double x = lx * f + px * (1 - f), y = ly * f + py * (1 - f), l = Math.Sqrt(x * x + y * y);
        ux = x / l; uy = y / l;
    }

    /// <summary>The place (berth or post) a boat of this kind would go to is clear of every other boat's hull.</summary>
    private bool PlaceFree(int berth, int slot, BoatKind kind, int self)
    {
        double len = TownRulesRiver.BoatLength[(int)kind];
        PlaceAt(RiverPlan!, berth, slot, len, TownRulesRiver.BoatHalfBeam[(int)kind], out _, out double sy);
        var bs = R!.Boats;
        for (int j = 0; j < bs.Length; j++)
        {
            var o = bs[j];
            if (j == self || o.Phase == BoatPhase.Gone || o.Id < 0) continue;
            double oh = BoatLen(o) / 2;
            if (o.Y - oh < sy + len / 2 - 1e-6 && o.Y + oh > sy - len / 2 + 1e-6) return false;
        }
        return true;
    }

    /// <summary>A boat wants the river: it is going out, or going to a place it does not yet lie at.</summary>
    private static bool WantsRiver(BoatState b) => b.Phase is BoatPhase.Leaving or BoatPhase.Arriving;

    private void StepBoats()
    {
        var r = R!; var rp = RiverPlan!;
        if (!r.PlotGiven[rp.PlotOf(RiverPlotKind.Landing).Id]) return;
        var bs = r.Boats;
        for (int i = 0; i < bs.Length; i++) { bs[i].PrevX = bs[i].X; bs[i].PrevY = bs[i].Y; }
        // A town saved before: a boat lying where its place no longer is is put at its place on the first tick.
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            if (b.Phase is BoatPhase.Waiting or BoatPhase.Moored)
            {
                Spot(b, out double sx, out double sy);
                if (Math.Abs(b.Y - sy) > 1e-6 || Math.Abs(b.X - sx) > 1e-6) { b.X = b.PrevX = sx; b.Y = b.PrevY = sy; b.Speed = 0; }
            }
        }
        // Berths freed this tick go to boats waiting at their posts (they then want the river).
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            if (b.Phase != BoatPhase.Waiting) continue;
            int free = FreeBerth();
            if (free >= 0) { b.Berth = free; b.WaitSlot = -1; b.Phase = BoatPhase.Arriving; }
        }
        // The river's right of way: given back, then to the first who wants it (going out first, then the lower number).
        int h = r.ReachHolder;
        if (h >= bs.Length || h >= 0 && (bs[h].Phase == BoatPhase.Gone || !WantsRiver(bs[h]))) h = -1;
        if (h < 0)
        {
            for (int i = 0; i < bs.Length; i++)
            {
                var b = bs[i];
                if (b.Phase == BoatPhase.Gone || b.Id < 0 || !WantsRiver(b)) continue;
                if (b.Phase == BoatPhase.Arriving && !PlaceFree(b.Berth, b.WaitSlot, b.Kind, i)) continue;
                if (h < 0) { h = i; continue; }
                bool bo = b.Phase == BoatPhase.Leaving, ho = bs[h].Phase == BoatPhase.Leaving;
                if (bo != ho ? bo : b.Id < bs[h].Id) h = i;
            }
        }
        // A new boat only when the river is free and its place clear: it takes the right of way at once.
        if (h < 0 && HighWater && Time >= r.NextBoatAt)
            for (int i = 0; i < bs.Length && h < 0; i++)
                if (bs[i].Phase == BoatPhase.Gone) { SpawnBoat(bs[i]); if (bs[i].Phase == BoatPhase.Arriving) h = i; }
        r.ReachHolder = h;
        int n = Plan.Map.Size;
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            switch (b.Phase)
            {
                case BoatPhase.Arriving: if (h == i) StepArriving(b); else b.Speed = 0; break;
                case BoatPhase.Waiting:
                    b.Patience -= TownRules.Dt;
                    if (b.Patience <= 0) Leave(b, true);
                    break;
                case BoatPhase.Moored:
                    b.Patience -= TownRules.Dt;
                    if (b.Loaded >= b.Want) Leave(b, false);
                    else if (b.Patience <= 0) Leave(b, true);
                    break;
                case BoatPhase.Leaving:
                    if (h == i) StepLeaving(b); else b.Speed = 0;
                    if (b.Y >= n + 1) { b.Phase = BoatPhase.Gone; b.Berth = -1; b.Speed = 0; }
                    break;
            }
            if (b.Phase != BoatPhase.Gone)
            {
                double dx = b.X - b.PrevX, dy = b.Y - b.PrevY;
                if (dx * dx + dy * dy > 1e-8) b.Heading = Math.Atan2(dy, dx);
                else if (b.Phase is BoatPhase.Moored or BoatPhase.Waiting) b.Heading = -Math.PI / 2;
            }
        }
    }

    /// <summary>With the right of way: out sideways onto the line (from a post), along it to its place's row, then
    /// sideways onto its place.</summary>
    private void StepArriving(BoatState b)
    {
        var rp = RiverPlan!;
        Spot(b, out double sx, out double sy);
        double beam = BoatBeam(b);
        double line = LineAt(rp, b.Y, beam);
        if (Math.Abs(b.Y - sy) <= 1e-9 && b.Speed <= 1e-9)
        {
            b.X = Toward(b.X, sx, TownRulesRiver.BoatSideways * TownRules.Dt);
            if (Math.Abs(b.X - sx) <= 1e-9)
            {
                if (b.Berth >= 0) { b.Phase = BoatPhase.Moored; b.Patience = TownRulesRiver.BoatPatience[(int)b.Kind]; }
                else { b.Phase = BoatPhase.Waiting; b.Patience = TownRulesRiver.WaitPatience; }
                R!.ReachHolder = -1;     // it lies at its place: the river is free (it must ask again to move on)
            }
            return;
        }
        if (Math.Abs(b.X - line) > 1e-9 && b.Speed <= 1e-9) { b.X = Toward(b.X, line, TownRulesRiver.BoatSideways * TownRules.Dt); return; }
        int dir = sy < b.Y ? -1 : 1;
        double stop = Bridge(b, dir, sy);
        double drawY = rp.DrawRow + 0.5, was = b.Y;
        MoveAlong(b, dir, stop);
        b.X = LineAt(rp, b.Y, beam);
        if (CrossingExists(RiverLinkKind.Drawbridge) && was > drawY && b.Y <= drawY && !b.TollPaid) { b.TollPaid = true; PayToll(); }
    }

    /// <summary>With the right of way: sideways out onto the line from its place, then down the river.</summary>
    private void StepLeaving(BoatState b)
    {
        var rp = RiverPlan!;
        double beam = BoatBeam(b), line = LineAt(rp, b.Y, beam);
        if (Math.Abs(b.X - line) > 1e-9 && b.Speed <= 1e-9) { b.X = Toward(b.X, line, TownRulesRiver.BoatSideways * TownRules.Dt); return; }
        double stop = Bridge(b, 1, double.MaxValue);
        MoveAlong(b, 1, stop);
        b.X = LineAt(rp, b.Y, beam);
    }

    /// <summary>The drawbridge: a boat not yet under the leaf stops with its leading end short of the passage until the
    /// leaf is fully up.</summary>
    private double Bridge(BoatState b, int dir, double stop)
    {
        if (!CrossingExists(RiverLinkKind.Drawbridge) || R!.Lift >= 1) return stop;
        double half = BoatLen(b) / 2, dr = RiverPlan!.DrawRow;
        if (dir < 0)
        {
            double at = PassBottom + half;
            if (b.Y - half >= dr + 1 - 1e-9 && stop < at) return Math.Min(b.Y, at);
        }
        else
        {
            double at = PassTop - half;
            if (b.Y + half <= dr + 1e-9 && stop > at) return Math.Max(b.Y, at);
        }
        return stop;
    }

    /// <summary>Along the river toward the stop row: gathering way up to BoatSpeed, losing it to stand at the stop.</summary>
    private static void MoveAlong(BoatState b, int dir, double stop)
    {
        double dist = dir < 0 ? b.Y - stop : stop - b.Y;
        if (dist <= 1e-9) { b.Speed = 0; return; }
        double dt = TownRules.Dt;
        double v = Math.Min(Math.Min(b.Speed + TownRulesRiver.BoatAccel * dt, TownRulesRiver.BoatSpeed), Math.Sqrt(2 * TownRulesRiver.BoatBrake * dist));
        v = Math.Max(v, Math.Min(b.Speed - TownRulesRiver.BoatBrake * dt, TownRulesRiver.BoatSpeed));
        if (v < 0) v = 0;
        double step = Math.Min(v * dt, dist);
        b.Y += dir * step;
        b.Speed = step >= dist - 1e-12 ? 0 : v;
    }

    private static double Toward(double a, double b, double step) => a < b ? Math.Min(b, a + step) : Math.Max(b, a - step);

    private int FreeBerth()
    {
        for (int k = 0; k < Berths; k++)
        {
            bool used = false;
            foreach (var o in R!.Boats) if (o.Phase is BoatPhase.Arriving or BoatPhase.Moored && o.Berth == k) used = true;
            if (!used) return k;
        }
        return -1;
    }

    private bool HullInPassage()
    {
        double dr = RiverPlan!.DrawRow;
        foreach (var b in R!.Boats)
            if (b.Phase != BoatPhase.Gone && b.Id >= 0 && b.Y + BoatLen(b) / 2 > dr && b.Y - BoatLen(b) / 2 < dr + 1) return true;
        return false;
    }

    /// <summary>The drawbridge is wanted up: a boat's hull is in its passage, or a boat's leading end is within three
    /// rows of it with its way through it (walkers are kept off meanwhile).</summary>
    private bool BoatNearDraw()
    {
        foreach (var b in R!.Boats)
        {
            if (b.Phase is not (BoatPhase.Arriving or BoatPhase.Leaving)) continue;
            double half = BoatLen(b) / 2;
            if (b.Y + half > PassTop && b.Y - half < PassBottom) return true;
            double target = double.MaxValue;
            if (b.Phase == BoatPhase.Arriving) Spot(b, out _, out target);
            if (target < b.Y)
            {
                double lead = b.Y - half;
                if (lead >= PassBottom && target - half < PassBottom && lead - PassBottom < 3.0) return true;
            }
            else
            {
                double lead = b.Y + half;
                if (lead <= PassTop && target + half > PassTop && PassTop - lead < 3.0) return true;
            }
        }
        return false;
    }
}
