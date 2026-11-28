using System;

namespace TideToll.Sim.Town;

/// <summary>
/// n6 round 9: a loaded town's boats put where this rule has them, and the stack: on a map whose lower berth the harbour
/// pool could not make passable (RiverPlan.Stack), the upper berth is taken first (FreeBerth), a boat at the upper berth
/// goes out only when the lower is empty, and no boat takes the lower berth while the upper one's boat is ready to go:
/// nobody passes a boat lying at the lower berth.
/// </summary>
public sealed partial class Town
{
    /// <summary>Set once the boats of a loaded town have been put where this rule has them (not saved).</summary>
    private bool _boatsSettled;

    /// <summary>On the first tick (a new age, or a town saved under an earlier rule; a state this rule makes is left as it
    /// is): a boat lying where its place no longer is is put at its place; a boat bound for a waiting place other than post
    /// 0 takes it if it is free, else goes; every boat in the stream (not lying at a place) is put on the line; then a boat
    /// going out in the stretch without holding it, or on the line above a boat coming in, goes (it was leaving). The
    /// drawing places boats afresh on a load.</summary>
    private void SettleBoats()
    {
        _boatsSettled = true;
        var bs = R!.Boats;
        int h = R.ReachHolder;
        if (h >= bs.Length || h >= 0 && (bs[h].Phase == BoatPhase.Gone || !WantsStretch(bs[h]))) h = R.ReachHolder = -1;
        bool postUsed = false, quayUsed = false;
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            if (b.Phase == BoatPhase.Gone || b.Id < 0 || i == h) continue;     // (the holder is where this rule has it)
            if (b.Berth < 0 && b.WaitSlot >= 0 && b.Phase is BoatPhase.Waiting or BoatPhase.Arriving)
            {
                // (slots: post 0, and the second berth's place while it is one; an old save's other slots take what is free)
                int slot = !postUsed ? 0 : !quayUsed && SecondWaitAtQuay ? 1 : -1;
                if (b.WaitSlot == 1 && !RiverPlan!.Stack && !quayUsed) slot = 1;   // (it stays at the second berth's place)
                if (slot < 0) { b.Phase = BoatPhase.Gone; b.Berth = b.WaitSlot = -1; b.Speed = 0; continue; }
                if (slot == 0) postUsed = true; else quayUsed = true;
                b.WaitSlot = slot;
            }
            if (b.Phase is BoatPhase.Waiting or BoatPhase.Moored)
            {
                PlaceXY(b, PlaceOf(b) < 0 ? PlacePost0 : PlaceOf(b), out double sx, out double sy);
                if (Math.Abs(b.X - sx) > 1e-9 || Math.Abs(b.Y - sy) > 1e-9) { b.X = b.PrevX = sx; b.Y = b.PrevY = sy; b.Speed = 0; }
            }
            else if (!LyingAtAPlace(b) && Math.Abs(b.X - LineX(b, b.Y)) > 1e-9)
                { b.X = b.PrevX = LineX(b, b.Y); b.Speed = 0; }    // (in the stream under an earlier rule: onto the line)
        }
        // Then the direction: a boat going out in the stretch without holding it, or on the line above a boat coming in
        // on the line (they would meet), goes (it was leaving).
        double inLow = double.MinValue;
        for (int i = 0; i < bs.Length; i++) if (bs[i].Phase == BoatPhase.Arriving && bs[i].Id >= 0 && OnTheLine(bs[i])) inLow = Math.Max(inLow, bs[i].Y);
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            if (b.Phase != BoatPhase.Leaving || b.Id < 0 || i == h || !OnTheLine(b)) continue;
            if (InStretch(b) || inLow > b.Y) { b.Phase = BoatPhase.Gone; b.Berth = -1; b.Speed = 0; }
        }
    }

    private bool OnTheLine(BoatState b) => Math.Abs(b.X - LineX(b, b.Y)) < 1e-9 && !LyingAtAPlace(b);

    /// <summary>Boat b lies exactly at one of the places (a berth, post 0, the second berth's place).</summary>
    internal bool LyingAtAPlace(BoatState b)
    {
        foreach (int p in Places(RiverPlan!))
        {
            PlaceXY(b, p, out double x, out double y);
            if (Math.Abs(b.X - x) < 1e-9 && Math.Abs(b.Y - y) < 1e-9) return true;
        }
        return false;
    }

    /// <summary>Boat b lies at a waiting place (post 0, or the second berth's place while it is one) moving on from it.</summary>
    private bool OnPost(BoatState b)
    {
        PlaceXY(b, PlacePost0, out double x, out double y);
        if (Math.Abs(b.X - x) < 1e-9 && Math.Abs(b.Y - y) < 1e-9) return true;
        if (RiverPlan!.Stack || b.Berth == 1) return false;     // (lying at the second berth's place, not bound for it)
        PlaceXY(b, 1, out x, out y);
        return Math.Abs(b.X - x) < 1e-9 && Math.Abs(b.Y - y) < 1e-9;
    }

    /// <summary>The stack's rules for boat i (RiverPlan.Stack): it may go out from the upper berth only when the lower
    /// is empty. A pure test: the retargeting (StackRetarget) is done before it is asked.</summary>
    private bool StackAllows(int i)
    {
        if (!RiverPlan!.Stack) return true;
        var bs = R!.Boats; var b = bs[i];
        PlaceXY(b, 0, out _, out double upperY);
        if (!(b.Phase == BoatPhase.Leaving && Math.Abs(b.Y - upperY) < 1e-9)) return true;
        StackSeen(i, out bool lowerUsed, out _);
        return !lowerUsed;
    }

    /// <summary>The stack (RiverPlan.Stack): a boat bound for the lower berth while the upper's boat goes out comes to
    /// post 0 instead, if it is free and the boat is not yet in the landing stretch, and on to the upper berth once that
    /// boat is out; else it takes the lower berth after all, and the upper boat waits for it to go.</summary>
    private void StackRetarget(int i)
    {
        if (!RiverPlan!.Stack) return;
        var bs = R!.Boats; var b = bs[i];
        if (!(b.Phase == BoatPhase.Arriving && b.Berth == 1)) return;
        StackSeen(i, out _, out bool upperOut);
        if (!upperOut || InStretch(b)) return;
        for (int j = 0; j < bs.Length; j++)
            if (j != i && bs[j].Phase != BoatPhase.Gone && bs[j].Id >= 0 && (bs[j].Berth < 0 && bs[j].WaitSlot == 0 || OnPost(bs[j]))) return;
        b.Berth = -1; b.WaitSlot = 0;
    }

    /// <summary>What the stack's rules look at, for boat i: the lower berth used by another (bound for it and off the
    /// post, lying there, or going out from it and not yet away), and a boat going out from the upper berth.</summary>
    private void StackSeen(int i, out bool lowerUsed, out bool upperOut)
    {
        var bs = R!.Boats; var b = bs[i];
        PlaceXY(b, 0, out _, out double upperY);
        PlaceXY(b, 1, out _, out double lowerY);
        lowerUsed = upperOut = false;
        for (int j = 0; j < bs.Length; j++)
        {
            var o = bs[j];
            if (j == i || o.Phase == BoatPhase.Gone || o.Id < 0) continue;
            // (one bound for the lower berth still at the post takes the upper berth instead)
            if (o.Berth == 1 && (o.Phase == BoatPhase.Moored || o.Phase == BoatPhase.Arriving && !OnPost(o))) lowerUsed = true;
            if (o.Phase == BoatPhase.Leaving && Math.Abs(o.Y - lowerY) < 1e-9 && !OutGoing(j, o)) lowerUsed = true;
            if (o.Phase == BoatPhase.Leaving && Math.Abs(o.Y - upperY) < 1e-9) upperOut = true;
        }
    }

}
