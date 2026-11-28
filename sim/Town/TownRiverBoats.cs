using System;

namespace TideToll.Sim.Town;

/// <summary>
/// n6 round 9: the boats' traffic. The simulation is the only place where a boat waits; the drawing shows it, smoothed.
/// A boat is a rigid hull (TownRulesRiver.BoatLength by twice BoatHalfBeam) with way on it (Speed, gathered and lost at
/// BoatAccel / BoatBrake). Under way it sails on the mover's line (Town.LineAt, both ways); sideways (BoatSideways) only
/// standing, between the line and its place (a berth or post 0; TownRiverLine.cs).
/// <list type="bullet">
/// <item><b>One right of way for the whole river</b> (<see cref="RiverState.ReachHolder"/>, saved as before): at most one
/// boat is under way anywhere; every other lies at its berth or post 0. A boat takes it to go out (from its berth or the
/// post), to move from the post to a berth come free, or to come in: a new boat comes onto the map only when the river is
/// free and its place is clear, and takes it at once, so nobody waits in the stream. It is given back when the boat lies at
/// its place or has left the map. Order: going out before coming in, then the lower boat number; a new boat last.</item>
/// <item><b>The stack</b> (a map whose lower berth the harbour pool could not make passable, RiverPlan.Stack): the upper
/// berth is taken first, a boat at the upper berth goes out only when the lower is empty, and no boat takes the lower berth
/// while the upper one's boat is ready to go: nobody passes a boat lying at the lower berth.</item>
/// <item><b>The drawbridge</b>: the boat under way holds with its leading end short of the leaf's footprint until the leaf
/// is fully up; the leaf stays up while a hull is in the passage (BoatNearDraw).</item>
/// </list>
/// By index over the fixed array of boats; no allocation.
/// </summary>
public sealed partial class Town
{
    internal static double BoatLen(BoatState b) => TownRulesRiver.BoatLength[(int)b.Kind];
    internal static double BoatBeam(BoatState b) => TownRulesRiver.BoatHalfBeam[(int)b.Kind];

    /// <summary>Rows of the drawbridge's passage: the leaf's footprint and a margin each side.</summary>
    public double PassTop => RiverPlan!.DrawRow - 0.8;
    public double PassBottom => RiverPlan!.DrawRow + 1.8;

    /// <summary>The line's x for boat b at row y.</summary>
    internal double LineX(BoatState b, double y) => LineAt(RiverPlan!, (int)b.Kind, y);

    /// <summary>Boat b's place code (berth or post 0; -1 none).</summary>
    private static int PlaceOf(BoatState b) => b.Berth >= 0 ? b.Berth : b.WaitSlot >= 0 ? PlacePost0 : -1;

    private void PlaceXY(BoatState b, int place, out double x, out double y) => PlacePose(RiverPlan!, place, (int)b.Kind, out x, out y, out _, out _);

    /// <summary>For tests and the drawing: boat b's rigid hull's heading: the line's on the line; a place's at it; turning
    /// between the two while it moves sideways at a place's row; else straight up-river.</summary>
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

    /// <summary>Boat b lies exactly at its place.</summary>
    private bool AtPlace(BoatState b)
    {
        int p = PlaceOf(b);
        if (p < 0) return false;
        PlaceXY(b, p, out double x, out double y);
        return Math.Abs(b.X - x) < 1e-9 && Math.Abs(b.Y - y) < 1e-9;
    }

    /// <summary>Whether boat b wants the right of way: going out (until it is off the map), or coming in (or moving on from
    /// the post) and not yet lying at its place.</summary>
    private bool WantsRiver(BoatState b) => b.Id >= 0 && (b.Phase == BoatPhase.Leaving || b.Phase == BoatPhase.Arriving && !AtPlace(b));

    /// <summary>No other boat's hull lies in the rows of boat i's place.</summary>
    private bool PlaceClear(int i)
    {
        var bs = R!.Boats; var b = bs[i];
        int place = PlaceOf(b);
        if (place < 0) return true;
        PlaceXY(b, place, out _, out double sy);
        return RowsClear(i, sy, BoatLen(b) / 2);
    }

    private bool RowsClear(int i, double y, double h)
    {
        var bs = R!.Boats;
        for (int j = 0; j < bs.Length; j++)
        {
            var o = bs[j];
            if (j == i || o.Phase == BoatPhase.Gone || o.Id < 0) continue;
            double oh = BoatLen(o) / 2;
            if (o.Y - oh < y + h - 1e-6 && o.Y + oh > y - h + 1e-6) return false;
        }
        return true;
    }

    /// <summary>The stack's rules for boat i (RiverPlan.Stack): it may go out from the upper berth only when the lower
    /// is empty, and may take the lower berth only when the upper's boat is not waiting to go out.</summary>
    private bool StackAllows(int i)
    {
        if (!RiverPlan!.Stack) return true;
        var bs = R!.Boats; var b = bs[i];
        PlaceXY(b, 0, out _, out double upperY);
        bool upperOut = false, lowerUsed = false;
        for (int j = 0; j < bs.Length; j++)
        {
            var o = bs[j];
            if (j == i || o.Phase == BoatPhase.Gone || o.Id < 0) continue;
            if (o.Phase is BoatPhase.Moored or BoatPhase.Arriving && o.Berth == 1) lowerUsed = true;
            if (o.Phase == BoatPhase.Leaving && Math.Abs(o.Y - upperY) < 1e-9) upperOut = true;
        }
        if (b.Phase == BoatPhase.Leaving && Math.Abs(b.Y - upperY) < 1e-9 && lowerUsed) return false;
        if (b.Phase == BoatPhase.Arriving && b.Berth == 1 && upperOut) return false;
        return true;
    }

    private void StepBoats()
    {
        var r = R!; var rp = RiverPlan!;
        if (!r.PlotGiven[rp.PlotOf(RiverPlotKind.Landing).Id]) return;
        var bs = r.Boats;
        for (int i = 0; i < bs.Length; i++) { bs[i].PrevX = bs[i].X; bs[i].PrevY = bs[i].Y; }
        if (!_boatsSettled) SettleBoats();
        // The right of way: given back, then given to the first who may have it (going out first, then coming in).
        int h = r.ReachHolder;
        if (h >= bs.Length || h >= 0 && (bs[h].Phase == BoatPhase.Gone || !WantsRiver(bs[h]))) h = -1;
        if (h < 0)
        {
            for (int i = 0; i < bs.Length; i++)
            {
                var b = bs[i];
                if (b.Phase == BoatPhase.Gone || !WantsRiver(b) || !StackAllows(i)) continue;
                if (b.Phase == BoatPhase.Arriving && !PlaceClear(i)) continue;
                if (h < 0) { h = i; continue; }
                bool bo = b.Phase == BoatPhase.Leaving, ho = bs[h].Phase == BoatPhase.Leaving;
                if (bo != ho ? bo : bo ? b.Id < bs[h].Id : b.Y < bs[h].Y - 1e-9 || Math.Abs(b.Y - bs[h].Y) <= 1e-9 && b.Id < bs[h].Id) h = i;
            }
        }
        // A new boat, last: only when nobody holds the river and nobody else wants it.
        if (h < 0 && HighWater && Time >= r.NextBoatAt)
        {
            bool wanted = false;
            for (int i = 0; i < bs.Length; i++) if (bs[i].Phase != BoatPhase.Gone && WantsRiver(bs[i])) wanted = true;
            for (int i = 0; i < bs.Length && !wanted; i++)
                if (bs[i].Phase == BoatPhase.Gone && SpawnBoat(bs[i])) { h = i; break; }
        }
        r.ReachHolder = h;
        int n = Plan.Map.Size;
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            switch (b.Phase)
            {
                case BoatPhase.Arriving: if (h == i) StepArriving(b); else b.Speed = 0; break;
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
                    if (h == i) StepLeaving(b); else b.Speed = 0;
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

    /// <summary>Set once the boats of a loaded town have been put where this rule has them (not saved).</summary>
    private bool _boatsSettled;

    /// <summary>On the first tick (a new age, or a town saved under an earlier rule): a boat lying where its place no longer
    /// is is put at its place; a boat bound for a waiting place other than post 0 waits there if it is free; a boat going
    /// out in the stream, or one that has no place left, is gone (it was leaving, or would wait in the stream); a boat
    /// coming in in the stream goes on to its place, the nearest first, one at a time (the right of way's order). The
    /// drawing places boats afresh on a load.</summary>
    private void SettleBoats()
    {
        _boatsSettled = true;
        var bs = R!.Boats;
        int h = R.ReachHolder;
        if (h >= bs.Length || h >= 0 && (bs[h].Phase == BoatPhase.Gone || !WantsRiver(bs[h]))) h = R.ReachHolder = -1;
        bool postUsed = false;
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            if (b.Phase == BoatPhase.Gone || b.Id < 0 || i == h) continue;     // (the holder is where this rule has it)
            if (b.Berth < 0 && b.WaitSlot >= 0 && b.Phase is BoatPhase.Waiting or BoatPhase.Arriving)
            {
                if (postUsed) { b.Phase = BoatPhase.Gone; b.Berth = b.WaitSlot = -1; b.Speed = 0; continue; }
                postUsed = true; b.WaitSlot = 0;
            }
            if (b.Phase is BoatPhase.Waiting or BoatPhase.Moored)
            {
                PlaceXY(b, PlaceOf(b) < 0 ? PlacePost0 : PlaceOf(b), out double sx, out double sy);
                if (Math.Abs(b.X - sx) > 1e-9 || Math.Abs(b.Y - sy) > 1e-9) { b.X = b.PrevX = sx; b.Y = b.PrevY = sy; b.Speed = 0; }
            }
            else if (b.Phase == BoatPhase.Leaving && Math.Abs(b.X - LineX(b, b.Y)) < 1e-6)
                { b.Phase = BoatPhase.Gone; b.Berth = -1; b.Speed = 0; }
            else if (b.Phase == BoatPhase.Arriving && !AtPlace(b) && Math.Abs(b.X - LineX(b, b.Y)) > 1e-9)
            {
                // (in the stream under an earlier rule, or standing at its post to move on: on the line, or at the post)
                if (b.Berth >= 0 && b.WaitSlot < 0 && OnPost(b)) continue;
                b.X = b.PrevX = LineX(b, b.Y); b.Speed = 0;
            }
        }
    }

    /// <summary>Boat b lies at post 0 (moving on from it to a berth).</summary>
    private bool OnPost(BoatState b)
    {
        PlaceXY(b, PlacePost0, out double x, out double y);
        return Math.Abs(b.X - x) < 1e-9 && Math.Abs(b.Y - y) < 1e-9;
    }

    /// <summary>With the right of way: out of its place onto the line if it lies at one (standing), up the line to its
    /// place's row, then sideways onto it.</summary>
    private void StepArriving(BoatState b)
    {
        var rp = RiverPlan!;
        PlaceXY(b, PlaceOf(b), out double sx, out double sy);
        double lineX = LineX(b, b.Y);
        if (Math.Abs(b.Y - sy) <= 1e-9)
        {
            b.Speed = 0;
            b.X = Toward(b.X, sx, TownRulesRiver.BoatSideways * TownRules.Dt);
            if (Math.Abs(b.X - sx) <= 1e-9)
            {
                if (b.Berth >= 0) { b.Phase = BoatPhase.Moored; b.Patience = TownRulesRiver.BoatPatience[(int)b.Kind]; }
                else { b.Phase = BoatPhase.Waiting; b.Patience = TownRulesRiver.WaitPatience; }
                R!.ReachHolder = -1;     // it lies at its place: the river is free
            }
            return;
        }
        if (Math.Abs(b.X - lineX) > 1e-9)
        {
            b.Speed = 0;
            b.X = Toward(b.X, lineX, TownRulesRiver.BoatSideways * TownRules.Dt);
            return;
        }
        int dir = sy < b.Y ? -1 : 1;                   // -1 up-river (the usual way), +1 down (from a waiting place above)
        double stop = Bridge(b, dir, sy);
        double drawY = rp.DrawRow + 0.5, was = b.Y;
        MoveAlong(b, dir, stop);
        b.X = LineX(b, b.Y);
        if (CrossingExists(RiverLinkKind.Drawbridge) && was > drawY && b.Y <= drawY && !b.TollPaid) { b.TollPaid = true; PayToll(); }
    }

    /// <summary>With the right of way: sideways out onto the line from its place, then down the river and off the map.</summary>
    private void StepLeaving(BoatState b)
    {
        double lineX = LineX(b, b.Y);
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

    /// <summary>A free berth (the upper first), none while the stack forbids the lower.</summary>
    private int FreeBerth()
    {
        for (int k = 0; k < Berths; k++)
        {
            bool used = false;
            foreach (var o in R!.Boats) if (o.Phase is BoatPhase.Arriving or BoatPhase.Moored && o.Berth == k) used = true;
            if (used) continue;
            if (k == 1 && RiverPlan!.Stack && UpperGoingOut()) continue;
            return k;
        }
        return -1;
    }

    private bool UpperGoingOut()
    {
        var bs = R!.Boats;
        for (int j = 0; j < bs.Length; j++)
        {
            var o = bs[j];
            if (o.Phase != BoatPhase.Leaving || o.Id < 0) continue;
            PlaceXY(o, 0, out _, out double uy);
            if (Math.Abs(o.Y - uy) < 1e-9) return true;
        }
        return false;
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
