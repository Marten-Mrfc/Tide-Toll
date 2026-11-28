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

    /// <summary>Boat b's place code (berth, post 0, or the second berth's place as a waiting place; -1 none).</summary>
    /// <summary>(round 9: waiting slot 0 is post 0; slot 1, used only while the quay has one berth and its berths are not a
    /// stack, is the second berth's place at the quay, where a boat waits alongside.)</summary>
    private int PlaceOf(BoatState b) => b.Berth >= 0 ? b.Berth : b.WaitSlot == 1 && !RiverPlan!.Stack ? 1 : b.WaitSlot >= 0 ? PlacePost0 : -1;

    /// <summary>The second berth's place serves as a waiting place while only one berth is bought (not on a stack map).</summary>
    internal bool SecondWaitAtQuay => Berths == 1 && !RiverPlan!.Stack;

    /// <summary>Waiting slots a new boat may be given.</summary>
    internal int WaitSlots => SecondWaitAtQuay ? 2 : 1;

    private void PlaceXY(BoatState b, int place, out double x, out double y) => PlacePose(RiverPlan!, place, (int)b.Kind, out x, out y, out _, out _);

    /// <summary>For the drawing: boat slot i's rigid hull's heading (HullDir; (0, 1) when it is not on the river).</summary>
    public void BoatHullDir(int i, out double ux, out double uy)
    {
        ux = 0; uy = 1;
        if (R == null || i < 0 || i >= R.Boats.Length || R.Boats[i].Phase == BoatPhase.Gone || R.Boats[i].Id < 0) return;
        HullDir(R.Boats[i], out ux, out uy);
    }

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

    /// <summary>The drawbridge: a boat not yet in the passage stops with its leading end short of it until the leaf is
    /// fully up.</summary>
    private double Bridge(BoatState b, int dir, double stop)
    {
        if (!CrossingExists(RiverLinkKind.Drawbridge) || R!.Lift >= 1 && R.OnDraw == 0) return stop;   // (round 9: never under a walker)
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

    /// <summary>Along the river toward the stop row: gathering way at BoatAccel up to top (TopSpeed), losing it at BoatBrake
    /// to stand at the stop; never past it.</summary>
    private static void MoveAlong(BoatState b, int dir, double stop, double top)
    {
        double dist = dir < 0 ? b.Y - stop : stop - b.Y;
        if (dist <= 1e-9) { b.Speed = 0; return; }
        double dt = TownRules.Dt;
        double v = Math.Min(Math.Min(b.Speed + TownRulesRiver.BoatAccel * dt, top), Math.Sqrt(2 * TownRulesRiver.BoatBrake * dist));
        v = Math.Max(v, Math.Min(b.Speed - TownRulesRiver.BoatBrake * dt, top));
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
            // (the second berth's place holds a boat waiting there)
            if (k == 1) foreach (var o in R!.Boats) if (o.Phase is BoatPhase.Waiting or BoatPhase.Arriving && o.Berth < 0 && o.WaitSlot == 1) used = true;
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

    /// <summary>The drawbridge is wanted up: a boat's hull is in its passage, or a boat's leading end is within
    /// TownRulesRiver.DrawApproach rows of the passage with its way through it (walkers are kept off meanwhile).</summary>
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
                if (lead >= PassBottom && target - half < PassBottom && lead - PassBottom < TownRulesRiver.DrawApproach) return true;
            }
            else
            {
                double lead = b.Y + half;
                if (lead <= PassTop && target + half > PassTop && PassTop - lead < TownRulesRiver.DrawApproach) return true;
            }
        }
        return false;
    }
}
