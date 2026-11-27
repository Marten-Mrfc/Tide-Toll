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
        // (round 8: off the river's smoothed middle, as the drawing's lanes are, and kept 0.15 off the banks over a
        // barge's length)
        double mid = MidAt(rp, y), half = TownRulesRiver.BoatLength[1] / 2;
        double e = double.MaxValue, w = double.MinValue;
        for (int d = -2; d <= 2; d++) { e = Math.Min(e, EastAtI(map, y + d * 0.5)); w = Math.Max(w, WestAtI(map, y + d * 0.5)); }
        return down ? Math.Min(mid + TownRulesRiver.LaneDown, e - beam - 0.15) : Math.Max(mid - TownRulesRiver.LaneUp, w + beam + 0.15);
    }

    /// <summary>The river's middle line: CourseX smoothed (Gaussian, three rows; the drawing's CourseRiver.Middle).</summary>
    internal static double MidAt(RiverPlan rp, double y)
    {
        int n = rp.CourseX.Length;
        double f = Math.Min(n - 1.0, Math.Max(0.0, y - 0.5));
        int i = (int)f, j = Math.Min(n - 1, i + 1); double u = f - i;
        return MidRow(rp, i) * (1 - u) + MidRow(rp, j) * u;
    }

    private static double MidRow(RiverPlan rp, int y)
    {
        int n = rp.CourseX.Length;
        double s = 0, ws = 0;
        for (int k = -9; k <= 9; k++) { double g = Math.Exp(-0.5 * (k / 3.0) * (k / 3.0)); s += g * rp.CourseX[Math.Clamp(y + k, 0, n - 1)]; ws += g; }
        return s / ws;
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

    /// <summary>The near and far water edges at row y, interpolated between rows (the drawing's CourseRiver.WestAt).</summary>
    internal static double WestAtI(MapData map, double y) => EdgeAt(map, y, true);
    internal static double EastAtI(MapData map, double y) => EdgeAt(map, y, false);
    private static double EdgeAt(MapData map, double y, bool west)
    {
        int n = map.Size;
        double f = Math.Min(n - 1.0, Math.Max(0.0, y - 0.5));
        int i = (int)f, j = Math.Min(n - 1, i + 1); double u = f - i;
        double a = west ? WestOf(map, i) : EastOf(map, i), b = west ? WestOf(map, j) : EastOf(map, j);
        return a * (1 - u) + b * u;
    }

    /// <summary>Where a boat lies at a berth (the quay's face, 0.35 into the water) or a post (0.14 off the bank over its
    /// length): its middle, straight up-river (the drawing's QuayX and PostX).</summary>
    internal static void PlaceAt(RiverPlan rp, MapData map, int berth, double postTop, double len, double beam, out double x, out double y)
    {
        if (berth >= 0) { y = rp.BerthY[berth]; x = WestAtI(map, y) + 0.35 + beam + 0.14; return; }
        y = postTop + len / 2;
        // (a post: turned along the near bank's chord over its length, its near side 0.14 off the bank at every row)
        PlaceDir(map, y, len, out double ux, out double uy);
        double s = ux / uy, m = double.MinValue, h = len / 2;
        for (int d = -5; d <= 5; d++) { double dy = d * h / 5; m = Math.Max(m, WestAtI(map, y + dy) - s * dy); }
        x = m + beam / uy + 0.14;
    }

    /// <summary>The direction a boat lying at a post lies in (along the near bank's chord over its length).</summary>
    internal static void PlaceDir(MapData map, double y, double len, out double ux, out double uy)
    {
        double dx = WestAtI(map, y + len / 2) - WestAtI(map, y - len / 2), l = Math.Sqrt(dx * dx + len * len);
        ux = dx / l; uy = len / l;
    }

    /// <summary>The room (each side, at most 0.1, the drawing's margin) between a boat of either kind lying at a berth (or a
    /// post with its bow at postTop) and one of either kind passing it in the down lane, both rigid.</summary>
    public static double PlaceRoom(RiverPlan rp, MapData map, int berth, double postTop)
    {
        double room = 0.1;
        for (int a = 0; a < 2; a++)
        {
            double la = TownRulesRiver.BoatLength[a], ba = TownRulesRiver.BoatHalfBeam[a];
            PlaceAt(rp, map, berth, postTop, la, ba, out double px, out double py);
            double pux = 0, puy = 1;
            if (berth < 0) PlaceDir(map, py, la, out pux, out puy);
            for (int m = 0; m < 2; m++)
            {
                double lm = TownRulesRiver.BoatLength[m], bm = TownRulesRiver.BoatHalfBeam[m];
                for (double ly = py - (la + lm) / 2 - 0.5; ly <= py + (la + lm) / 2 + 0.5; ly += 0.25)
                {
                    LaneHull(rp, map, ly, true, lm, bm, out double lx, out double lux, out double luy);
                    double g = 0.1;
                    while (g > -1.0 && RigidOverlap(px, py, pux, puy, la / 2, ba, lx, ly, lux, luy, lm / 2, bm, g)) g -= 0.05;
                    room = Math.Min(room, g);
                }
            }
        }
        return room;
    }

    internal static double PostRoom(RiverPlan rp, MapData map, double top) => PlaceRoom(rp, map, -1, top);

    /// <summary>The room between boats of either kind passing each other in the two lanes with their middles at rows wy (up)
    /// and ly (down), both rigid.</summary>
    public static double PassRoom(RiverPlan rp, MapData map, double wy)
    {
        double room = 0.1;
        for (int a = 0; a < 2; a++)
            for (int m = 0; m < 2; m++)
            {
                double la = TownRulesRiver.BoatLength[a], ba = TownRulesRiver.BoatHalfBeam[a], lm = TownRulesRiver.BoatLength[m], bm = TownRulesRiver.BoatHalfBeam[m];
                LaneHull(rp, map, wy, false, la, ba, out double wx, out double wux, out double wuy);
                for (double ly = wy - (la + lm) / 2 - 0.5; ly <= wy + (la + lm) / 2 + 0.5; ly += 0.25)
                {
                    LaneHull(rp, map, ly, true, lm, bm, out double lx, out double lux, out double luy);
                    double g = 0.1;
                    while (g > -1.0 && RigidOverlap(wx, wy, wux, wuy, la / 2, ba, lx, ly, lux, luy, lm / 2, bm, g)) g -= 0.05;
                    room = Math.Min(room, g);
                }
            }
        return room;
    }

    /// <summary>n6 round 6/8: the gate's row: from three rows under the barge at the lowest post a boat can need, the first
    /// row (within ten) where boats of either kind waiting there and passing pass with the drawing's room; else the
    /// roomiest.</summary>
    public static double ComputeGate(RiverPlan rp, MapData map)
    {
        double len = TownRulesRiver.BoatLength[1];
        double first = rp.WaitY[Math.Clamp(TownRulesRiver.MaxBoats - 2, 0, rp.WaitY.Length - 1)] + len + 3.0;
        double last = Math.Min(first + 10.0, map.Size - len - 1.0);
        double best = first, bestRoom = double.MinValue;
        for (double g = first; g <= last + 1e-9; g += 0.5)
        {
            double room = 0.1;
            for (int a = 0; a < 2; a++) room = Math.Min(room, PassRoom(rp, map, g + TownRulesRiver.BoatLength[a] / 2));
            if (room >= 0.1 - 1e-9) return g;
            if (room > bestRoom) { bestRoom = room; best = g; }
        }
        return best;
    }

    /// <summary>For tests: the static proof. The smallest room (each side; 0.1 is the drawing's margin) over: boats of either
    /// kind lying at both berths and the posts a boat can need against either kind passing; either kind passing each
    /// other in the two lanes on every row below the reach; and how far inside the banks a rigid hull in either lane
    /// stays on every row (negative: in a bank). Where the smallest is.</summary>
    public static double Proof(RiverPlan rp, MapData map, out string where)
    {
        double worst = 0.1; string w = "";
        void Take(double room, string at) { if (room < worst - 1e-9) { worst = room; w = at; } }
        for (int k = 0; k < 2; k++) Take(PlaceRoom(rp, map, k, 0), $"berth {k}");
        for (int k = 0; k < TownRulesRiver.MaxBoats - 1; k++) Take(PlaceRoom(rp, map, -1, rp.WaitY[k]), $"post {k} (row {rp.WaitY[k]:0.0})");
        int n = map.Size;
        for (double y = rp.GateY; y < n - 2.5; y += 0.5) Take(PassRoom(rp, map, y), $"passing at row {y:0.0}");
        for (int k = 0; k < 2; k++)
            for (int lane = 0; lane < 2; lane++)
            {
                double len = TownRulesRiver.BoatLength[k], beam = TownRulesRiver.BoatHalfBeam[k];
                for (double y = len; y < n - len; y += 0.25)
                {
                    LaneHull(rp, map, y, lane == 1, len, beam, out double x, out double ux, out double uy);
                    double inside = double.MaxValue;
                    for (int c = 0; c < 4; c++)
                    {
                        double sa = c < 2 ? len / 2 : -len / 2, sb = c % 2 == 0 ? beam : -beam;
                        double cx = x + ux * sa - uy * sb, cy = y + uy * sa + ux * sb;
                        inside = Math.Min(inside, Math.Min(cx - WestAtI(map, cy), EastAtI(map, cy) - cx));
                    }
                    if (inside < 0) Take(inside, $"{(k == 0 ? "rowboat" : "barge")} in the {(lane == 1 ? "down" : "up")} lane in a bank at row {y:0.0} ({inside:0.00})");
                }
            }
        where = w;
        return worst;
    }

    /// <summary>For tests: the direction boat b's rigid hull lies in: along its lane over its length, else straight.</summary>
    public void HullDir(BoatState b, out double ux, out double uy)
    {
        double beam = BoatBeam(b), len = BoatLen(b);
        for (int lane = 0; lane < 2; lane++)
        {
            bool down = lane == 1;
            if (Math.Abs(b.X - LaneX(b.Y, down, beam)) < 1e-9)
            {
                LaneHull(RiverPlan!, Plan.Map, b.Y, down, len, beam, out _, out ux, out uy);
                return;
            }
        }
        if (b.Berth < 0 && b.WaitSlot >= 0 && b.Phase is BoatPhase.Waiting or BoatPhase.Arriving)
        {
            Spot(b, out double sx, out double sy);
            if (Math.Abs(b.X - sx) < 1e-9 && Math.Abs(b.Y - sy) < 1e-9) { PlaceDir(Plan.Map, sy, len, out ux, out uy); return; }
        }
        ux = 0; uy = 1;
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
        // (round 8: where the drawing lies it, straight: the quay's face or the post)
        PlaceAt(rp, Plan.Map, b.Berth, b.Berth >= 0 ? 0 : rp.WaitY[Math.Max(0, b.WaitSlot)], BoatLen(b), BoatBeam(b), out x, out y);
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
                R!.ReachHolder = -1;     // (round 7's fix) it lies at its place: the reach is free; it asks again to move on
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
