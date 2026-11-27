using System;

namespace TideToll.Sim.Town;

/// <summary>
/// n6 round 5: the boats' traffic. The simulation is the only place where a boat waits; the drawing shows it, smoothed.
/// A boat is a hull (TownRulesRiver.BoatLength rows long, BoatHalfBeam each side of X) with way on it (Speed, gathered
/// and lost at BoatAccel / BoatBrake); it moves along the river (Y) only in its lane, and sideways (X, at BoatSideways)
/// only standing, between its lane and a berth or a post.
/// <list type="bullet">
/// <item><b>The landing reach</b> (rows <see cref="ReachTop"/> to <see cref="ReachGate"/>): one right of way,
/// <see cref="RiverState.ReachHolder"/>. At most one boat is under way in it; every other lies at its berth or post or
/// waits with its bow at the gate below it. A boat that wants to move in it (in from the gate, out from its berth or post,
/// from a post to a berth) takes it when it is free and the place it is going to is clear, and gives it back when it lies
/// at its place or is out below the gate by a barge's length. Order: going out before coming in, then the lower boat
/// number. In the reach the way up keeps to the down lane's side, clear of the boats lying at the near bank.</item>
/// <item><b>The drawbridge</b> (inside the reach): a boat holds with its leading end short of the leaf's footprint until
/// the leaf is fully up; the leaf stays up while a hull is in the passage (BoatNearDraw); walkers are kept off while it
/// does, as for any boat.</item>
/// <item>Outside the reach: two lanes; a boat keeps a boat length (and BoatSpacing) behind one moving the same way.</item>
/// </list>
/// By index over the fixed array of boats; no allocation.
/// </summary>
public sealed partial class Town
{
    internal static double BoatLen(BoatState b) => TownRulesRiver.BoatLength[(int)b.Kind];
    internal static double BoatBeam(BoatState b) => TownRulesRiver.BoatHalfBeam[(int)b.Kind];

    /// <summary>The landing reach's rows: from three rows above the upper berth's boat to the gate below the lowest
    /// post's barge (a boat waiting for the reach lies with its bow at the gate).</summary>
    public double ReachTop => RiverPlan!.BerthY[0] - TownRulesRiver.BoatLength[1] / 2 - 3.0;
    public double ReachGate => RiverPlan!.GateY;
    /// <summary>A boat going out gives the reach back once its bow end (up-river) is this far below: clear of a barge
    /// waiting at the gate.</summary>
    private double ReachRelease => ReachGate + TownRulesRiver.BoatLength[1] + 0.3;
    /// <summary>Rows of the drawbridge's passage: the leaf's footprint and a margin each side.</summary>
    public double PassTop => RiverPlan!.DrawRow - 0.8;
    public double PassBottom => RiverPlan!.DrawRow + 1.8;

    /// <summary>The lane's X at row y for a hull of this half beam: up (the near side) or down (the far side), kept off
    /// the banks where the river is narrow.</summary>
    internal double LaneX(double y, bool down, double beam) => LaneAt(RiverPlan!, Plan.Map, y, down, beam);

    internal static double LaneAt(RiverPlan rp, MapData map, double y, bool down, double beam)
    {
        int n = map.Size, row = Math.Clamp((int)Math.Floor(y), 0, n - 1);
        double cx = rp.CourseX[row];
        return down ? Math.Min(cx + TownRulesRiver.LaneDown, EastOf(map, row) - beam - 0.05)
                    : Math.Max(cx - TownRulesRiver.LaneUp, WestOf(map, row) + beam + 0.05);
    }

    internal static int WestOf(MapData map, int y)
    {
        int n = map.Size;
        for (int x = 0; x < n; x++) if (map.Water[y * n + x] != 0) return x;
        return n / 2;
    }

    internal static int EastOf(MapData map, int y)
    {
        int n = map.Size;
        for (int x = n - 1; x >= 0; x--) if (map.Water[y * n + x] != 0) return x + 1;
        return n / 2 + 1;
    }

    /// <summary>Two rigid hulls (rectangles: middle, unit direction along the length, half length, half beam, each grown
    /// by margin) overlap: separating axes.</summary>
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

    /// <summary>A rigid hull lying in a lane at row y: its middle on the lane, turned to the lane's heading over its length.</summary>
    private static void LaneHull(RiverPlan rp, MapData map, double y, bool down, double len, double beam, out double x, out double ux, out double uy)
    {
        x = LaneAt(rp, map, y, down, beam);
        double dx = LaneAt(rp, map, y + len / 2, down, beam) - LaneAt(rp, map, y - len / 2, down, beam);
        double l = Math.Sqrt(dx * dx + len * len);
        ux = dx / l; uy = len / l;
    }

    /// <summary>n6 round 6: the room (each side, at most 0.1) a barge lying along the near bank with its bow at row top
    /// keeps from a barge passing it in the down lane, both rigid, at the worst row they share.</summary>
    internal static double PostRoom(RiverPlan rp, MapData map, double top)
    {
        double len = TownRulesRiver.BoatLength[1], beam = TownRulesRiver.BoatHalfBeam[1];
        int n = map.Size;
        double py = top + len / 2;
        int mid = Math.Clamp((int)Math.Floor(py), 0, n - 1);
        double px = WestOf(map, mid) + beam + 0.05;
        double bdx = WestOf(map, Math.Clamp((int)Math.Floor(py + len / 2), 0, n - 1)) - WestOf(map, Math.Clamp((int)Math.Floor(py - len / 2), 0, n - 1));
        double bl = Math.Sqrt(bdx * bdx + len * len), pux = bdx / bl, puy = len / bl;
        double room = 0.1;
        for (double ly = py - len - 0.5; ly <= py + len + 0.5; ly += 0.25)
        {
            LaneHull(rp, map, ly, true, len, beam, out double lx, out double lux, out double luy);
            double m = 0.1;
            while (m > -1.0 && RigidOverlap(px, py, pux, puy, len / 2, beam, lx, ly, lux, luy, len / 2, beam, m)) m -= 0.05;
            room = Math.Min(room, m);
        }
        return room;
    }

    /// <summary>n6 round 6: the gate's row. From three rows under the barge at the lowest post a boat can need, the first
    /// row (within ten) where a barge waiting there in the up lane and a barge going out in the down lane, both rigid and
    /// turned to their lanes, pass a beam's room apart (0.1 each side, the drawing's check) at every row they share; if
    /// none does, the row in the window where they come nearest to it.</summary>
    public static double ComputeGate(RiverPlan rp, MapData map)
    {
        double len = TownRulesRiver.BoatLength[1], beam = TownRulesRiver.BoatHalfBeam[1];
        // (six rows under it: room for the drawn way across to the far side to be a long, easy S above the gate)
        double first = rp.WaitY[Math.Clamp(TownRulesRiver.MaxBoats - 2, 0, rp.WaitY.Length - 1)] + len + 6.0;
        double last = Math.Min(first + 10.0, map.Size - len - 1.0);
        double best = first, bestRoom = double.MinValue;
        for (double g = first; g <= last + 1e-9; g += 0.5)
        {
            double wy = g + len / 2;
            LaneHull(rp, map, wy, false, len, beam, out double wx, out double wux, out double wuy);
            double room = 0.1;               // the room each side they keep at the worst row they share (at most 0.1)
            for (double ly = wy - len - 0.5; ly <= wy + len + 0.5; ly += 0.25)
            {
                LaneHull(rp, map, ly, true, len, beam, out double lx, out double lux, out double luy);
                double m = 0.1;
                while (m > -1.0 && RigidOverlap(wx, wy, wux, wuy, len / 2, beam, lx, ly, lux, luy, len / 2, beam, m)) m -= 0.05;
                room = Math.Min(room, m);
            }
            if (room >= 0.1 - 1e-9) return g;
            if (room > bestRoom) { bestRoom = room; best = g; }
        }
        return best;
    }

    /// <summary>Where across the river boat b's hull lies at row y: a boat in a lane bends with it (its lane at that row);
    /// one standing off its lane (at a berth or post, or moving sideways) is where it is.</summary>
    internal double HullX(BoatState b, double y)
    {
        double beam = BoatBeam(b);
        if (Math.Abs(b.X - LaneX(b.Y, true, beam)) < 1e-9) return LaneX(y, true, beam);
        if (Math.Abs(b.X - LaneX(b.Y, false, beam)) < 1e-9) return LaneX(y, false, beam);
        // off its lane (at its berth or post, or moving sideways): it lies along the near bank
        int n = Plan.Map.Size;
        return b.X + WaterWest(Math.Clamp((int)Math.Floor(y), 0, n - 1)) - WaterWest(Math.Clamp((int)Math.Floor(b.Y), 0, n - 1));
    }



    /// <summary>Where boat b lies at its place (berth, or post with its bow at the post's row).</summary>
    private void Spot(BoatState b, out double x, out double y)
    {
        var rp = RiverPlan!;
        y = b.Berth >= 0 ? rp.BerthY[b.Berth] : rp.WaitY[Math.Max(0, b.WaitSlot)] + BoatLen(b) / 2;
        // along the near bank, its beam and a little off it (the drawing lies it at the quay's face or the post)
        x = WaterWest(Math.Clamp((int)Math.Floor(y), 0, Plan.Map.Size - 1)) + BoatBeam(b) + 0.05;
    }

    private int WaterWest(int y) => WestOf(Plan.Map, y);

    private bool InReach(BoatState b) => b.Y - BoatLen(b) / 2 < ReachGate - 1e-9 && b.Y + BoatLen(b) / 2 > ReachTop;

    /// <summary>Whether boat b wants the reach: going out and not yet below it; coming in (or moving to its place) with its
    /// bow at the gate or in the reach and not yet lying at its place.</summary>
    private bool WantsReach(BoatState b)
    {
        if (b.Phase == BoatPhase.Leaving) return b.Y - BoatLen(b) / 2 <= ReachRelease;
        if (b.Phase != BoatPhase.Arriving) return false;
        return b.Y - BoatLen(b) / 2 <= ReachGate + 1e-6;
    }

    /// <summary>The place boat b is going to is clear: no other boat's hull lies in its rows at the near side.</summary>
    private bool PlaceClear(int i)
    {
        var bs = R!.Boats; var b = bs[i];
        Spot(b, out _, out double sy);
        double h = BoatLen(b) / 2;
        for (int j = 0; j < bs.Length; j++)
        {
            var o = bs[j];
            if (j == i || o.Phase == BoatPhase.Gone || o.Id < 0) continue;
            double oh = BoatLen(o) / 2;
            if (o.Y - oh < sy + h - 1e-6 && o.Y + oh > sy - h + 1e-6) return false;
        }
        return true;
    }

    private void StepBoats()
    {
        var r = R!; var rp = RiverPlan!;
        if (!r.PlotGiven[rp.PlotOf(RiverPlotKind.Landing).Id]) return;
        var bs = r.Boats;
        for (int i = 0; i < bs.Length; i++) { bs[i].PrevX = bs[i].X; bs[i].PrevY = bs[i].Y; }
        // A town saved before round 5: a boat lying where its place no longer is (the old waiting places lay two rows
        // apart, hull on hull) is put at its place at once, on the first tick after loading (the drawing places boats
        // afresh on a load).
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            if (b.Phase is BoatPhase.Waiting or BoatPhase.Moored)
            {
                Spot(b, out double sx, out double sy);
                if (Math.Abs(b.Y - sy) > 1e-6 || Math.Abs(b.X - sx) > 1e-6) { b.X = b.PrevX = sx; b.Y = b.PrevY = sy; b.Speed = 0; }
            }
        }
        // The reach: given back, then given to the first who wants it (going out first, then the lower number).
        int h = r.ReachHolder;
        if (h >= bs.Length || h >= 0 && (bs[h].Phase == BoatPhase.Gone || !WantsReach(bs[h]))) h = -1;
        if (h < 0)
        {
            for (int i = 0; i < bs.Length; i++)
            {
                var b = bs[i];
                if (b.Phase == BoatPhase.Gone || b.Id < 0 || !WantsReach(b)) continue;
                if (b.Phase == BoatPhase.Arriving && !PlaceClear(i)) continue;
                if (h < 0) { h = i; continue; }
                bool bo = b.Phase == BoatPhase.Leaving, ho = bs[h].Phase == BoatPhase.Leaving;
                if (bo != ho ? bo : b.Id < bs[h].Id) h = i;
            }
        }
        r.ReachHolder = h;
        int n = Plan.Map.Size;
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            switch (b.Phase)
            {
                case BoatPhase.Gone:
                    if (HighWater && Time >= r.NextBoatAt) SpawnBoat(b);
                    break;
                case BoatPhase.Arriving: StepArriving(i, b, h == i); break;
                case BoatPhase.Waiting:
                {
                    int free = FreeBerth();
                    if (free >= 0) { b.Berth = free; b.WaitSlot = -1; b.Phase = BoatPhase.Arriving; break; }
                    b.Patience -= TownRules.Dt;
                    if (b.Patience <= 0) Leave(b, true);
                    break;
                }
                case BoatPhase.Moored:
                    b.Patience -= TownRules.Dt;
                    if (b.Loaded >= b.Want) Leave(b, false);
                    else if (b.Patience <= 0) Leave(b, true);
                    break;
                case BoatPhase.Leaving:
                    StepLeaving(i, b, h == i);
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

    /// <summary>Coming in (or moving to its place): in its lane to its place's row, then sideways onto it.</summary>
    private void StepArriving(int i, BoatState b, bool holder)
    {
        var r = R!; var rp = RiverPlan!;
        Spot(b, out double sx, out double sy);
        double len = BoatLen(b), half = len / 2;
        bool inReach = InReach(b) || holder;
        double laneX = LaneX(b.Y, inReach, BoatBeam(b));          // in the reach the way keeps to the far side
        if (Math.Abs(b.Y - sy) <= 1e-9)
        {
            // at its row: sideways onto its place (the reach is its; a boat already lying there is gone by then)
            if (!holder) { b.Speed = 0; return; }
            b.Speed = 0;
            b.X = Toward(b.X, sx, TownRulesRiver.BoatSideways * TownRules.Dt);
            if (Math.Abs(b.X - sx) <= 1e-9)
            {
                if (b.Berth >= 0) { b.Phase = BoatPhase.Moored; b.Patience = TownRulesRiver.BoatPatience[(int)b.Kind]; }
                else { b.Phase = BoatPhase.Waiting; b.Patience = TownRulesRiver.WaitPatience; }
            }
            return;
        }
        int dir = sy < b.Y ? -1 : 1;                   // -1 up-river (the usual way), +1 down to a post (an old save)
        double stop = sy;
        if (!holder)
        {
            // without the reach: stay where it is in the reach, else stop with the bow at the gate
            stop = InReach(b) ? b.Y : Math.Max(sy, ReachGate + half);
            if (dir > 0) stop = b.Y;
        }
        else if (Math.Abs(b.X - laneX) > 1e-9)
        {
            // first out into its lane, standing
            b.Speed = 0;
            b.X = Toward(b.X, laneX, TownRulesRiver.BoatSideways * TownRules.Dt);
            return;
        }
        stop = Bridge(b, dir, stop);
        stop = Behind(i, b, dir, stop);
        double drawY = rp.DrawRow + 0.5, was = b.Y;
        MoveAlong(b, dir, stop);
        b.X = holder || !InReach(b) ? LaneX(b.Y, holder, BoatBeam(b)) : b.X;
        if (CrossingExists(RiverLinkKind.Drawbridge) && was > drawY && b.Y <= drawY && !b.TollPaid) { b.TollPaid = true; PayToll(); }
    }

    /// <summary>Going out: with the reach, sideways out into the down lane from its place, then down the river.</summary>
    private void StepLeaving(int i, BoatState b, bool holder)
    {
        double laneX = LaneX(b.Y, true, BoatBeam(b));
        bool inReach = b.Y - BoatLen(b) / 2 <= ReachRelease;
        if (inReach && !holder) { b.Speed = 0; return; }
        if (Math.Abs(b.X - laneX) > 1e-9 && b.Speed <= 1e-9 && inReach)
        {
            b.X = Toward(b.X, laneX, TownRulesRiver.BoatSideways * TownRules.Dt);
            return;
        }
        double stop = Bridge(b, 1, double.MaxValue);
        stop = Behind(i, b, 1, stop);
        MoveAlong(b, 1, stop);
        b.X = LaneX(b.Y, true, BoatBeam(b));
    }

    /// <summary>The drawbridge: a boat not yet in the passage stops with its leading end short of it until the leaf is
    /// fully up.</summary>
    private double Bridge(BoatState b, int dir, double stop)
    {
        if (!CrossingExists(RiverLinkKind.Drawbridge) || R!.Lift >= 1) return stop;
        double half = BoatLen(b) / 2;
        double dr = RiverPlan!.DrawRow;
        if (dir < 0)
        {
            double at = PassBottom + half;                   // bow at the passage's lower edge
            if (b.Y - half >= dr + 1 - 1e-9 && stop < at) return Math.Min(b.Y, at);    // (not under the leaf yet)
        }
        else
        {
            double at = PassTop - half;                      // stern (going down) at its upper edge
            if (b.Y + half <= dr + 1e-9 && stop > at) return Math.Max(b.Y, at);
        }
        return stop;
    }

    /// <summary>A boat length (and BoatSpacing) behind the nearest boat ahead moving the same way.</summary>
    private double Behind(int i, BoatState b, int dir, double stop)
    {
        var bs = R!.Boats;
        for (int j = 0; j < bs.Length; j++)
        {
            var o = bs[j];
            if (j == i || o.Phase == BoatPhase.Gone || o.Id < 0) continue;
            if (j != R!.ReachHolder && InReach(o)) continue;     // lying at its place in the reach, out of the lanes
            bool same = dir < 0 ? o.Phase == BoatPhase.Arriving : o.Phase == BoatPhase.Leaving;
            if (!same) continue;
            double gap = (BoatLen(b) + BoatLen(o)) / 2 + TownRulesRiver.BoatSpacing;
            if (dir < 0 && o.Y < b.Y) stop = Math.Max(stop, Math.Min(b.Y, o.Y + gap));
            if (dir > 0 && o.Y > b.Y) stop = Math.Min(stop, Math.Max(b.Y, o.Y - gap));
        }
        return stop;
    }

    /// <summary>Along the river toward the stop row: gathering way at BoatAccel up to BoatSpeed, losing it at BoatBrake
    /// to stand at the stop; never past it.</summary>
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

    /// <summary>A new boat comes in at the map's edge only when no boat's hull lies there.</summary>
    private bool SpawnClear()
    {
        double y = Plan.Map.Size + 0.5, h = TownRulesRiver.BoatLength[1] / 2 + TownRulesRiver.BoatSpacing;
        foreach (var o in R!.Boats)
            if (o.Phase == BoatPhase.Arriving && Math.Abs(o.Y - y) < h + BoatLen(o) / 2) return false;
        return true;
    }

    private bool HullInPassage()
    {
        double dr = RiverPlan!.DrawRow;
        foreach (var b in R!.Boats)
            if (b.Phase != BoatPhase.Gone && b.Id >= 0 && b.Y + BoatLen(b) / 2 > dr && b.Y - BoatLen(b) / 2 < dr + 1) return true;
        return false;
    }

    /// <summary>The drawbridge is wanted up: a boat's hull is in its passage, or a boat's leading end is within three
    /// rows of the passage with its way through it (walkers are kept off meanwhile).</summary>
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
