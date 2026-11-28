using System;

namespace TideToll.Sim.Town;

/// <summary>
/// n6 round 9: the boats' traffic. The simulation is the only place where a boat waits; the drawing shows it, smoothed.
/// A boat is a rigid hull (TownRulesRiver.BoatLength by twice BoatHalfBeam) with way on it (Speed, gathered and lost at
/// BoatAccel / BoatBrake). Under way it sails on the mover's line (Town.LineAt, both ways); sideways (BoatSideways) only
/// standing, between the line and its place (a berth, a post, the gate; TownRiverLine.cs).
/// <para><b>Nobody passes anybody under way.</b> Two rights of way, at most one boat under way in each:</para>
/// <list type="bullet">
/// <item><b>The landing reach</b> (rows <see cref="ReachTop"/> to <see cref="ReachGate"/>): <see cref="RiverState.ReachHolder"/>.
/// A boat that wants to move in it (in from the gate, out from its berth or post, from a post to a berth) takes it when it
/// is free and the place it is going to is clear, and gives it back when it lies at its place, or (going out) once its
/// bow is past the boat lying at the gate.</item>
/// <item><b>The lower river</b> (from the gate to the mouth): held by the one boat under way in it: a boat going out (it
/// takes the reach only when the lower river is free, and keeps it until it is off the map), or a boat coming in, from
/// the mouth until it lies at the gate (or goes on into the reach). Nothing is stored for it: it is read from the boats.</item>
/// <item>Going out before coming in: while a boat wants out, no boat is given the reach to come in and no new boat comes.
/// A boat coming in that cannot take the reach as it comes to the gate lies at the gate.</item>
/// <item><b>The drawbridge</b> (inside the reach): a boat holds with its leading end short of the leaf's footprint until
/// the leaf is fully up; the leaf stays up while a hull is in the passage (BoatNearDraw).</item>
/// </list>
/// By index over the fixed array of boats; no allocation.
/// </summary>
public sealed partial class Town
{
    internal static double BoatLen(BoatState b) => TownRulesRiver.BoatLength[(int)b.Kind];
    internal static double BoatBeam(BoatState b) => TownRulesRiver.BoatHalfBeam[(int)b.Kind];

    /// <summary>The landing reach's rows: from three rows above the upper berth's barge to the gate.</summary>
    public double ReachTop => RiverPlan!.BerthY[0] - TownRulesRiver.BoatLength[1] / 2 - 3.0;
    public double ReachGate => RiverPlan!.GateY;
    /// <summary>A boat going out gives the reach back once its bow (up-river end) is this far below the gate: past a barge
    /// lying there.</summary>
    private double ReachRelease => ReachGate + TownRulesRiver.BoatLength[1] + 0.3;
    /// <summary>Rows of the drawbridge's passage: the leaf's footprint and a margin each side.</summary>
    public double PassTop => RiverPlan!.DrawRow - 0.8;
    public double PassBottom => RiverPlan!.DrawRow + 1.8;
    /// <summary>A boat coming in asks for the reach this many rows before its bow reaches the gate (so it need not stop).</summary>
    private const double GateAsk = 3.0;

    /// <summary>The line's x for boat b at row y.</summary>
    internal double LineX(BoatState b, double y) => LineAt(RiverPlan!, (int)b.Kind, y);

    /// <summary>Boat b's place code (berth or post; -1 none).</summary>
    private static int PlaceOf(BoatState b) => b.Berth >= 0 ? b.Berth : b.WaitSlot >= 0 ? PlacePost(b.WaitSlot) : -1;

    private void PlaceXY(BoatState b, int place, out double x, out double y) => PlacePose(RiverPlan!, place, (int)b.Kind, out x, out y, out _, out _);

    /// <summary>Boat b lies exactly at the gate.</summary>
    private bool AtGate(BoatState b)
    {
        PlaceXY(b, PlaceGate, out double gx, out double gy);
        return Math.Abs(b.Y - gy) < 1e-9 && Math.Abs(b.X - gx) < 1e-9;
    }

    /// <summary>For tests and the drawing: boat b's rigid hull's heading: the line's chord on the line; a place's heading
    /// at it; turning between the two while it moves sideways at a place's row; else straight up-river.</summary>
    public void HullDir(BoatState b, out double ux, out double uy)
    {
        var rp = RiverPlan!; int k = (int)b.Kind;
        double lx = LineAt(rp, k, b.Y);
        if (Math.Abs(b.X - lx) < 1e-9) { LineDir(rp, k, b.Y, out ux, out uy); return; }
        foreach (int p in Places(rp))
        {
            PlacePose(rp, p, k, out double px, out double py, out double pux, out double puy);
            if (Math.Abs(b.Y - py) > 1e-9) continue;
            double f = Math.Abs(px - lx) < 1e-9 ? 1 : Math.Clamp((b.X - lx) / (px - lx), 0, 1);
            SidePose(rp, p, k, f, out _, out _, out ux, out uy);
            return;
        }
        ux = 0; uy = 1;
    }

    private bool InReach(BoatState b) => b.Y - BoatLen(b) / 2 < ReachGate - 1e-9 && b.Y + BoatLen(b) / 2 > ReachTop;
    private bool InLower(BoatState b) => b.Y + BoatLen(b) / 2 > ReachGate + 1e-9;

    /// <summary>Whether boat b wants the reach: going out and not yet past the gate's boat; coming in (or moving on to its
    /// place) with its bow at the gate or above it, or within GateAsk of it, and not yet lying at its place.</summary>
    private bool WantsReach(BoatState b)
    {
        if (b.Phase == BoatPhase.Leaving) return b.Y - BoatLen(b) / 2 <= ReachRelease;
        if (b.Phase != BoatPhase.Arriving || PlaceOf(b) == PlaceGate) return false;   // (bound for the gate: it never enters the reach)
        return b.Y - BoatLen(b) / 2 <= ReachGate + GateAsk + 1e-6;
    }

    /// <summary>The lower river is busy for boat i: another boat is under way in it or holds it.</summary>
    private bool LowerBusy(int i)
    {
        var bs = R!.Boats;
        for (int j = 0; j < bs.Length; j++)
        {
            var o = bs[j];
            if (j == i || o.Phase == BoatPhase.Gone || o.Id < 0) continue;
            if (o.Phase == BoatPhase.Leaving && (j == R.ReachHolder || InLower(o))) return true;
            if (o.Phase == BoatPhase.Arriving && InLower(o) && !AtGate(o)) return true;
        }
        return false;
    }

    /// <summary>A boat wants out and does not yet hold the reach (going out before coming in).</summary>
    private bool OutWaiting()
    {
        var bs = R!.Boats;
        for (int j = 0; j < bs.Length; j++)
            if (bs[j].Phase == BoatPhase.Leaving && j != R.ReachHolder && WantsReach(bs[j])) return true;
        return false;
    }

    /// <summary>The place boat b is going to is clear: no other boat's hull lies in its rows.</summary>
    private bool PlaceClear(int i)
    {
        var bs = R!.Boats; var b = bs[i];
        int place = PlaceOf(b);
        if (place < 0) return true;
        PlaceXY(b, place, out _, out double sy);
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
        // A town saved before: a boat lying where its place no longer is is put at its place, and a boat under way below
        // the reach onto the line, at once, on the first tick after loading (the drawing places boats afresh on a load).
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            if (b.Phase == BoatPhase.Gone || b.Id < 0) continue;
            if (b.Phase is BoatPhase.Waiting or BoatPhase.Moored)
            {
                PlaceXY(b, PlaceOf(b) < 0 ? PlacePost(0) : PlaceOf(b), out double sx, out double sy);
                if (Math.Abs(b.Y - sy) > 1e-6 || Math.Abs(b.X - sx) > 1e-6) { b.X = b.PrevX = sx; b.Y = b.PrevY = sy; b.Speed = 0; }
            }
            else if (!InReach(b) && Math.Abs(b.Y - GateMid(b)) > 1e-9 && Math.Abs(b.X - LineX(b, b.Y)) > 1e-6) { b.X = b.PrevX = LineX(b, b.Y); }
        }
        // A boat coming in bound for a post takes a berth come free before it reaches the reach.
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            if (b.Phase != BoatPhase.Arriving || b.Berth >= 0 || b.WaitSlot < 0 || InReach(b) || i == r.ReachHolder) continue;
            int free = FreeBerth();
            if (free >= 0) { b.Berth = free; b.WaitSlot = -1; }
        }
        // The reach: given back, then given to the first who may have it (going out first, then the lower number).
        int h = r.ReachHolder;
        if (h >= bs.Length || h >= 0 && (bs[h].Phase == BoatPhase.Gone || !WantsReach(bs[h]))) h = -1;
        r.ReachHolder = h;
        if (h < 0)
        {
            bool outWants = false;
            for (int i = 0; i < bs.Length; i++) if (bs[i].Phase == BoatPhase.Leaving && bs[i].Id >= 0 && WantsReach(bs[i])) outWants = true;
            for (int i = 0; i < bs.Length; i++)
            {
                var b = bs[i];
                if (b.Phase == BoatPhase.Gone || b.Id < 0 || !WantsReach(b)) continue;
                if (b.Phase == BoatPhase.Leaving) { if (LowerBusy(i)) continue; }
                else
                {
                    if (outWants || !PlaceClear(i)) continue;
                    if (InLower(b) && LowerBusy(i)) continue;
                }
                if (h < 0) { h = i; continue; }
                bool bo = b.Phase == BoatPhase.Leaving, ho = bs[h].Phase == BoatPhase.Leaving;
                if (bo != ho ? bo : b.Id < bs[h].Id) h = i;
            }
        }
        r.ReachHolder = h;
        // The lower river: the one boat under way there (the holder of the reach, if it is there; else the boat going
        // out lowest down, else the boat coming in nearest the gate); others there stand (only after an old save).
        int low = -1;
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            if (b.Phase is not (BoatPhase.Arriving or BoatPhase.Leaving) || b.Id < 0 || !InLower(b) || AtGate(b)) continue;
            if (b.Phase == BoatPhase.Arriving && i != h && WantsReach(b) && Math.Abs(b.Y - GateMid(b)) < 1e-9) continue;
            if (low < 0) { low = i; continue; }
            var l = bs[low];
            bool better = i == h ? true : low == h ? false
                : b.Phase != l.Phase ? b.Phase == BoatPhase.Leaving
                : b.Phase == BoatPhase.Leaving ? b.Y > l.Y : b.Y < l.Y;
            if (better) low = i;
        }
        int n = Plan.Map.Size;
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            switch (b.Phase)
            {
                case BoatPhase.Gone:
                    if (HighWater && Time >= r.NextBoatAt && !OutWaiting() && !LowerBusy(i) && GateClear()) SpawnBoat(b);
                    break;
                case BoatPhase.Arriving: StepArriving(i, b, h == i, low); break;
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
                    StepLeaving(i, b, h == i, low);
                    if (b.Y >= n + 1) { b.Phase = BoatPhase.Gone; b.Berth = -1; b.Speed = 0; if (r.ReachHolder == i) r.ReachHolder = -1; }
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

    /// <summary>The row of boat b's middle when it lies at the gate.</summary>
    private double GateMid(BoatState b) => ReachGate + BoatLen(b) / 2;

    /// <summary>No hull lies across the gate's rows (a new boat would come to lie there).</summary>
    private bool GateClear()
    {
        double top = ReachGate, bottom = ReachGate + TownRulesRiver.BoatLength[1];
        foreach (var o in R!.Boats)
            if (o.Phase != BoatPhase.Gone && o.Id >= 0 && o.Y - BoatLen(o) / 2 < bottom && o.Y + BoatLen(o) / 2 > top) return false;
        return true;
    }

    /// <summary>Coming in (or moving on to its place): up the line to the gate; with the reach, on up the line to its
    /// place's row and sideways onto it; without it, sideways onto the gate to lie there.</summary>
    private void StepArriving(int i, BoatState b, bool holder, int low)
    {
        var rp = RiverPlan!;
        int place = PlaceOf(b);
        PlaceXY(b, place < 0 ? PlacePost(0) : place, out double sx, out double sy);
        double lineX = LineX(b, b.Y);
        b.Speed = Math.Abs(b.X - lineX) > 1e-9 ? 0 : b.Speed;
        if (holder && Math.Abs(b.Y - sy) <= 1e-9)
        {
            // at its row: sideways onto its place
            b.Speed = 0;
            b.X = Toward(b.X, sx, TownRulesRiver.BoatSideways * TownRules.Dt);
            if (Math.Abs(b.X - sx) <= 1e-9)
            {
                if (b.Berth >= 0) { b.Phase = BoatPhase.Moored; b.Patience = TownRulesRiver.BoatPatience[(int)b.Kind]; }
                else { b.Phase = BoatPhase.Waiting; b.Patience = TownRulesRiver.WaitPatience; }
                R!.ReachHolder = -1;     // it lies at its place: the reach is free; it asks again to move on
            }
            return;
        }
        if (!holder)
        {
            if (InReach(b)) { b.Speed = 0; return; }                  // lying at its post, waiting for the reach
            if (i != low && !AtGate(b) && Math.Abs(b.Y - GateMid(b)) > 1e-9) { b.Speed = 0; return; }   // (an old save)
            double gy = GateMid(b);
            if (Math.Abs(b.Y - gy) <= 1e-9)
            {
                // at the gate's row without the reach: sideways onto the gate and lie there
                PlaceXY(b, PlaceGate, out double gx, out _);
                b.Speed = 0;
                b.X = Toward(b.X, gx, TownRulesRiver.BoatSideways * TownRules.Dt);
                // (a boat bound for the gate, the second place to wait for a berth, now waits there)
                if (place == PlaceGate && Math.Abs(b.X - gx) <= 1e-9) { b.Phase = BoatPhase.Waiting; b.Patience = TownRulesRiver.WaitPatience; }
                return;
            }
            MoveAlong(b, -1, Math.Max(gy, Math.Min(b.Y, gy)));
            b.X = LineX(b, b.Y);
            return;
        }
        if (Math.Abs(b.X - lineX) > 1e-9)
        {
            // first out onto the line, standing
            b.Speed = 0;
            b.X = Toward(b.X, lineX, TownRulesRiver.BoatSideways * TownRules.Dt);
            return;
        }
        int dir = sy < b.Y ? -1 : 1;                   // -1 up-river (the usual way), +1 down to a post (an old save)
        double stop = Bridge(b, dir, sy);
        double drawY = rp.DrawRow + 0.5, was = b.Y;
        MoveAlong(b, dir, stop);
        b.X = LineX(b, b.Y);
        if (CrossingExists(RiverLinkKind.Drawbridge) && was > drawY && b.Y <= drawY && !b.TollPaid) { b.TollPaid = true; PayToll(); }
    }

    /// <summary>Going out: with the reach, sideways out onto the line from its place, then down the river.</summary>
    private void StepLeaving(int i, BoatState b, bool holder, int low)
    {
        double lineX = LineX(b, b.Y);
        bool inReach = b.Y - BoatLen(b) / 2 <= ReachRelease;
        if (inReach && !holder || !inReach && i != low) { b.Speed = 0; return; }
        if (Math.Abs(b.X - lineX) > 1e-9 && b.Speed <= 1e-9)
        {
            b.X = Toward(b.X, lineX, TownRulesRiver.BoatSideways * TownRules.Dt);
            return;
        }
        double stop = Bridge(b, 1, double.MaxValue);
        MoveAlong(b, 1, stop);
        b.X = LineX(b, b.Y);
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
            if (o.Phase is BoatPhase.Arriving or BoatPhase.Leaving && Math.Abs(o.Y - y) < h + BoatLen(o) / 2) return false;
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
            int place = PlaceOf(b);
            if (b.Phase == BoatPhase.Arriving && place >= 0) PlaceXY(b, place, out _, out target);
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
