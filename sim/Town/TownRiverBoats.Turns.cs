using System;

namespace TideToll.Sim.Town;

/// <summary>
/// n6 round 9: whose turn it is on the river (TownRiverBoats.cs has the geometry of a move).
/// <list type="bullet">
/// <item><b>Nobody meets anybody.</b> The river has a direction: while a boat is under way coming in (or holds the landing
/// stretch to come in), no boat starts out, and the other way round. Boats going the same way follow one another on the
/// line, each at least <see cref="FollowGap"/> behind the one ahead (two coming in, one for each free place; or two going
/// out). Going out before coming in: while a boat wants out, no new boat comes and no boat is given the stretch to come in.</item>
/// <item><b>The landing stretch</b> (rows <see cref="StretchTop"/> to <see cref="StretchBottom"/>: the berths, the drawbridge
/// and post 0): one boat moves in it at a time, the holder of <see cref="RiverState.ReachHolder"/> (saved as before):
/// sideways to or from a place, along the line past the boats lying there. A boat coming in waits on the line with its bow
/// at the stretch's lower end until it is given the stretch; the first of two coming in is bound for the upper place, so
/// the second never passes a boat still moving. The holder gives the stretch back when it lies at its place, or (going out)
/// when its hull is below the stretch.</item>
/// <item><b>The stack</b> (RiverPlan.Stack): see TownRiverBoats.Load.cs.</item>
/// </list>
/// </summary>
public sealed partial class Town
{
    /// <summary>A follower keeps this much clear water (rows) behind the boat ahead, beyond their half lengths.</summary>
    public const double FollowGap = 1.0;

    /// <summary>The landing stretch's rows: three above the upper berth's barge to half a row below post 0's barge, or below
    /// a crossing's row there (RiverPlan.StretchEnd).</summary>
    public double StretchTop => RiverPlan!.BerthY[0] - TownRulesRiver.BoatLength[1] / 2 - 3.0;
    public double StretchBottom => RiverPlan!.StretchEnd;

    public bool InStretch(BoatState b) => InStretchRow(b.Y, BoatLen(b));
    /// <summary>A hull this long with its middle at row y lies (partly) in the landing stretch.</summary>
    public bool InStretchRow(double y, double len) => R != null && y - len / 2 < StretchBottom - 1e-9 && y + len / 2 > StretchTop + 1e-9;

    /// <summary>Boat b is coming in and not lying anywhere (on the line, or moving sideways at the stretch's places).</summary>
    private bool InComing(BoatState b) => b.Id >= 0 && b.Phase == BoatPhase.Arriving && !AtPlace(b) && !OnPost(b);
    /// <summary>Boat b is going out and has left its place (on the line or moving sideways off it).</summary>
    private bool OutGoing(int i, BoatState b) => b.Id >= 0 && b.Phase == BoatPhase.Leaving && (i == R!.ReachHolder || !InStretch(b));

    /// <summary>Whether boat b needs the stretch now: to move in it (coming in from its lower end or the post; going out
    /// from its place, until its hull is below it).</summary>
    private bool WantsStretch(BoatState b)
    {
        if (b.Id < 0) return false;
        if (b.Phase == BoatPhase.Leaving) return InStretch(b);
        if (b.Phase != BoatPhase.Arriving || AtPlace(b)) return false;
        return b.Y - BoatLen(b) / 2 <= StretchBottom + 1e-6;
    }

    private void StepBoats()
    {
        var r = R!; var rp = RiverPlan!;
        if (!r.PlotGiven[rp.PlotOf(RiverPlotKind.Landing).Id]) return;
        var bs = r.Boats;
        for (int i = 0; i < bs.Length; i++) { bs[i].PrevX = bs[i].X; bs[i].PrevY = bs[i].Y; }
        if (!_boatsSettled) SettleBoats();
        bool inActive = false, outActive = false, outWants = false;
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            if (b.Phase == BoatPhase.Gone) continue;
            if (InComing(b)) inActive = true;
            if (OutGoing(i, b)) outActive = true;
            // (a boat that wants out: one going out still in the landing stretch; below it, it is out and only meets
            // boats coming in from the mouth, which outActive keeps off)
            if (b.Phase == BoatPhase.Leaving && b.Id >= 0 && InStretch(b)) outWants = true;
        }
        // The stretch: given back, then given to the first who may have it (going out first, then the boat coming in that
        // is furthest up).
        int h = r.ReachHolder;
        if (h >= bs.Length || h >= 0 && (bs[h].Phase == BoatPhase.Gone || !WantsStretch(bs[h]))) h = -1;
        r.ReachHolder = h;     // (given back before anyone asks: StretchOut reads it)
        if (h < 0)
        {
            for (int i = 0; i < bs.Length; i++)
            {
                var b = bs[i];
                if (b.Phase == BoatPhase.Gone || !WantsStretch(b)) continue;
                StackRetarget(i);
                if (!StackAllows(i)) continue;
                if (b.Phase == BoatPhase.Leaving) { if (inActive) continue; }
                else
                {
                    // (one already on the river comes on in; one lying at the post moves on to a berth unless a boat is
                    // going out in the stretch or wants to: below the stretch they move apart)
                    if (InComing(b) ? outActive : outWants || StretchOut()) continue;
                    if (RiverPlan!.Stack && b.Berth == 1 && BerthFree(i, 0)) b.Berth = 0;   // (the stack: the upper berth first)
                    if (!PlaceClear(i)) continue;
                }
                if (h < 0) { h = i; continue; }
                bool bo = b.Phase == BoatPhase.Leaving, ho = bs[h].Phase == BoatPhase.Leaving;
                if (bo != ho ? bo : bo ? b.Id < bs[h].Id : b.Y < bs[h].Y - 1e-9 || Math.Abs(b.Y - bs[h].Y) <= 1e-9 && b.Id < bs[h].Id) h = i;
            }
        }
        r.ReachHolder = h;
        // A new boat: only while nobody is going out or wants to, with a place for it and the mouth clear.
        // (a Solo map: one boat on the map at a time, RiverPlan.Level)
        bool solo = rp.Level == RiverLevel.Solo && AnyBoat();
        if (!solo && !outActive && !outWants && HighWater && Time >= r.NextBoatAt && SpawnClear())
            for (int i = 0; i < bs.Length; i++)
                if (bs[i].Phase == BoatPhase.Gone && SpawnBoat(bs[i])) break;
        int n = Plan.Map.Size;
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            switch (b.Phase)
            {
                case BoatPhase.Arriving: StepArriving(i, b, h == i); break;
                case BoatPhase.Waiting:
                {
                    // (a boat waiting at the second berth's place takes that berth when it is bought)
                    int free = b.WaitSlot == 1 && !SecondWaitAtQuay && BerthFree(i, 1) ? 1 : FreeBerth();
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

    /// <summary>Coming in: up the line behind the boat ahead; without the stretch, its bow no further than the stretch's
    /// lower end; with it, out of the post onto the line if it lies there (standing), up the line to its place's row, then
    /// sideways onto it.</summary>
    private void StepArriving(int i, BoatState b, bool holder)
    {
        var rp = RiverPlan!;
        if (AtPlace(b))
        {
            // (already there: a boat waiting at the second berth's place when that berth is bought, or given it)
            if (b.Berth >= 0) { b.Phase = BoatPhase.Moored; b.Patience = TownRulesRiver.BoatPatience[(int)b.Kind]; }
            else { b.Phase = BoatPhase.Waiting; b.Patience = TownRulesRiver.WaitPatience; }
            if (holder) R!.ReachHolder = -1;
            return;
        }
        PlaceXY(b, PlaceOf(b), out double sx, out double sy);
        double lineX = LineX(b, b.Y);
        if (!holder)
        {
            if (Math.Abs(b.X - lineX) > 1e-9 || InStretch(b)) { b.Speed = 0; return; }   // lying at the post, or (an old save) in the stretch
            double stop = Math.Max(sy, StretchBottom + BoatLen(b) / 2);
            stop = Behind(i, b, -1, stop);
            MoveAlong(b, -1, stop, TopSpeed(b));
            b.X = LineX(b, b.Y);
            return;
        }
        if (Math.Abs(b.Y - sy) <= 1e-9)
        {
            b.Speed = 0;
            b.X = Toward(b.X, sx, TownRulesRiver.BoatSideways * TownRules.Dt);
            if (Math.Abs(b.X - sx) <= 1e-9)
            {
                if (b.Berth >= 0) { b.Phase = BoatPhase.Moored; b.Patience = TownRulesRiver.BoatPatience[(int)b.Kind]; }
                else { b.Phase = BoatPhase.Waiting; b.Patience = TownRulesRiver.WaitPatience; }
                R!.ReachHolder = -1;     // it lies at its place: the stretch is free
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
        double st = Bridge(b, dir, sy);
        double drawY = rp.DrawRow + 0.5, was = b.Y;
        MoveAlong(b, dir, st, TopSpeed(b));
        b.X = LineX(b, b.Y);
        if (CrossingExists(RiverLinkKind.Drawbridge) && was > drawY && b.Y <= drawY && !b.TollPaid) { b.TollPaid = true; PayToll(); }
    }

    /// <summary>Going out: with the stretch, sideways out onto the line from its place, then down the river behind the boat
    /// ahead; below the stretch, on down and off the map.</summary>
    private void StepLeaving(int i, BoatState b, bool holder)
    {
        if (InStretch(b) && !holder) { b.Speed = 0; return; }
        double lineX = LineX(b, b.Y);
        if (Math.Abs(b.X - lineX) > 1e-9 && b.Speed <= 1e-9)
        {
            b.X = Toward(b.X, lineX, TownRulesRiver.BoatSideways * TownRules.Dt);
            return;
        }
        double stop = Bridge(b, 1, double.MaxValue);
        stop = Behind(i, b, 1, stop);
        MoveAlong(b, 1, stop, TopSpeed(b));
        b.X = LineX(b, b.Y);
    }

    /// <summary>A boat's top speed down or up the rows: TownRulesRiver.OpenRiverSpeed on the open river, BoatSpeed in the
    /// landing stretch (it loses the difference at BoatBrake as it comes in), each along the line.</summary>
    private double TopSpeed(BoatState b)
    {
        // (meant along the line: where it runs aslant the boat's way down the rows is less by the line's slope. The slope is
        // read over one row's chord, so on a segment of the line that bends inside that row a boat runs up to about 1.15
        // times this along the line (seeds 1 to 19 measured; game-boats bounds a frame's step by the map's own ratio))
        double v = InStretch(b) ? TownRulesRiver.BoatSpeed : TownRulesRiver.OpenRiverSpeed;
        double s = LineX(b, b.Y + 0.5) - LineX(b, b.Y - 0.5);
        return v / Math.Sqrt(1 + s * s);
    }

    /// <summary>A boat going out holds the stretch or lies in it moving off its place.</summary>
    private bool StretchOut()
    {
        var bs = R!.Boats;
        for (int j = 0; j < bs.Length; j++) if (bs[j].Phase == BoatPhase.Leaving && bs[j].Id >= 0 && j == R.ReachHolder) return true;
        return false;
    }

    /// <summary>Berth k is not taken by a boat other than i (bound for it, lying there, or going out from it).</summary>
    private bool BerthFree(int i, int k)
    {
        var bs = R!.Boats;
        for (int j = 0; j < bs.Length; j++) if (j != i && bs[j].Phase is BoatPhase.Arriving or BoatPhase.Moored && bs[j].Berth == k) return false;
        // (a boat going out still lying there holds it too)
        for (int j = 0; j < bs.Length; j++)
            if (j != i && bs[j].Phase == BoatPhase.Leaving && bs[j].Id >= 0 && !OutGoing(j, bs[j]) && Math.Abs(bs[j].Y - RiverPlan!.BerthY[k]) < 1e-9) return false;
        return true;
    }

    /// <summary>A boat lies at waiting slot k's place (post 0, or the second berth's place) whatever it is bound for.</summary>
    internal bool WaitPlaceLying(int k)
    {
        var bs = R!.Boats;
        for (int j = 0; j < bs.Length; j++)
        {
            var o = bs[j];
            if (o.Phase == BoatPhase.Gone || o.Id < 0) continue;
            PlaceXY(o, k == 0 ? PlacePost0 : 1, out double x, out double y);
            if (Math.Abs(o.X - x) < 1e-9 && Math.Abs(o.Y - y) < 1e-9) return true;
        }
        return false;
    }

    private bool AnyBoat()
    {
        foreach (var o in R!.Boats) if (o.Phase != BoatPhase.Gone && o.Id >= 0) return true;
        return false;
    }

    /// <summary>A follower's stop: FollowGap of clear water behind the nearest boat ahead on the line going the same way.</summary>
    private double Behind(int i, BoatState b, int dir, double stop)
    {
        var bs = R!.Boats;
        for (int j = 0; j < bs.Length; j++)
        {
            var o = bs[j];
            if (j == i || o.Phase == BoatPhase.Gone || o.Id < 0) continue;
            if (dir < 0 ? !InComing(o) : !OutGoing(j, o)) continue;     // (only boats under way: lying ones are passed)
            double gap = (BoatLen(b) + BoatLen(o)) / 2 + FollowGap;
            if (dir < 0 && o.Y < b.Y) stop = Math.Max(stop, Math.Min(b.Y, o.Y + gap));
            if (dir > 0 && o.Y > b.Y) stop = Math.Min(stop, Math.Max(b.Y, o.Y - gap));
        }
        return stop;
    }

    /// <summary>A new boat comes in at the map's edge only when the boat before it is clear of the mouth.</summary>
    private bool SpawnClear()
    {
        double y = Plan.Map.Size + 0.5, h = TownRulesRiver.BoatLength[1] / 2 + FollowGap;
        foreach (var o in R!.Boats)
            if (o.Phase != BoatPhase.Gone && o.Id >= 0 && Math.Abs(o.Y - y) < h + BoatLen(o) / 2) return false;   // (any boat, lying ones too)
        return true;
    }
}
