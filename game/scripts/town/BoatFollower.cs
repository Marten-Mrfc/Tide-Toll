using System;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// Night 6 (boats-build-sheet.md, items 1 and 3): one drawn boat on its course, ported from the prototype
/// (tools/mockup/boat_course.py, build_path and follow). The prototype sees a whole visit at once; here the path is
/// built in pieces as the simulation's phases come: up the lane and the S in to the berth or to a mooring post; post to
/// berth; push-off, the turning arc to starboard and the far lane down. Each point carries the simulation's y it stands
/// for, so the simulation's y gives a target distance along the path; the drawn boat runs toward it with eased speed and
/// a bow that turns at a limited rate, and is never ahead of it. Plain C# (no engine), stepped in game seconds:
/// <see cref="Step"/> with the prototype's 0.1 s gives the prototype's numbers (sim.tests/BoatCourseTests.cs).
/// </summary>
public sealed class BoatFollower
{
    public readonly BoatPath P;
    public readonly CourseRiver R;
    private readonly CourseShape _k;
    private const double StepRows = 0.05;

    public int Id = -1, Berth = -1, Slot = -1;
    public double Beam, Length;
    public BoatPhase Phase;
    private int _a, _b;               // the piece the simulation's y is read on: path points [_a, _b)
    private bool _hold;               // lying at the end of the piece (moored, waiting)
    private bool _started;
    public double SAlong, Speed, X, Y, Heading, Lag;
    /// <summary>Path index where the way out begins (-1 before Leaving), and its distance: the push-off and the arc
    /// stand on [OutS, ArcEndS].</summary>
    public int OutAt = -1;
    public double OutS, ArcEndS;
    public bool Done;
    /// <summary>Going out stern first (a barge: too long to turn in the river).</summary>
    public bool Astern;
    public const double CatchUp = 0.4;
    /// <summary>Whether it held in its last step (stopping at <see cref="HardCap"/>), and for how long.</summary>
    public bool Yielding;
    public double YieldTime;
    /// <summary>How long it has held lately (any hold; counts down at half speed once it goes on).</summary>
    public double HeldFor;
    /// <summary>The furthest along its course it may go (the traffic rule's stop point; RiverBoats sets it each step).</summary>
    public double HardCap = double.MaxValue;
    /// <summary>Where along its course the simulation's place puts it (before any hold): Lag is measured to it.</summary>
    public double Want;
    /// <summary>Lying at the end of its piece (moored at a berth or at a post), stopped, out of the channel.</summary>
    public bool Lying => _hold && P.Count > 0 && SAlong >= P.S[_b - 1] - 0.05 && Speed < 0.05;
    /// <summary>Lying or about to lie: the simulation has it moored or waiting (the piece ends where it lies).</summary>
    public bool Holding => _hold;
    /// <summary>Where its present piece of course starts (where it lay before the simulation sent it on).</summary>
    public double PieceStart => P.Count > 0 ? P.S[Math.Min(_a, P.Count - 1)] : 0;

    public BoatFollower(CourseRiver r)
    {
        R = r; _k = r.Shape; P = new BoatPath(_k);
    }

    /// <summary>A new boat (or the first sight of one): its way in, from the simulation's y now.</summary>
    public void Begin(int id, double beam, double length, BoatPhase phase, int berth, int slot, double simY)
    {
        Id = id; Beam = beam; Length = length; Berth = berth; Slot = slot; Phase = phase;
        P.Clear(); OutAt = -1; Done = false; Astern = false; YieldTime = 0; _started = false; Speed = 0; SAlong = 0;
        if (phase == BoatPhase.Leaving)
        {
            // Seen first already leaving (a loaded town): straight down the far lane.
            double y0 = simY;
            for (double y = y0; y < R.N + 1.5; y += StepRows) P.Add(R.Down(y), y, y);
            P.Finish(); _a = 0; _b = P.Count; _hold = false;
            P.Point(0, out X, out Y, out Heading, out _);
            return;
        }
        if (berth >= 0)
            LaneIn(R.BerthY[berth], R.QuayX(berth, beam), Math.Max(simY, R.SimBerthY[berth]), R.SimBerthY[berth]);
        else
            LaneIn(R.PostY(Math.Max(0, slot), length), R.PostX(Math.Max(0, slot), beam, length), Math.Max(simY, SimPost(Math.Max(0, slot), length)), SimPost(Math.Max(0, slot), length),
                _k.ByBeam ? PostS(Math.Max(0, slot), length) : _k.SLen);
        _hold = phase is BoatPhase.Moored or BoatPhase.Waiting;
        if (_hold) _a = P.Count - 1;
        P.Finish();
        // Its place before the first step: the course's start (so nothing is drawn between its last place and here).
        P.Point(0, out X, out Y, out Heading, out _);
        Lag = 0;
    }

    private void LaneIn(double yEnd, double xEnd, double yFrom, double simEnd, double sLen = -1)
    {
        if (sLen <= 0) sLen = _k.SLen;
        int i0 = P.Count;
        double sc = Math.Abs(yFrom - yEnd) > 1e-9 ? (yFrom - simEnd) / (yFrom - yEnd) : 1;
        double y = yFrom;
        while (y > yEnd + 1e-9)
        {
            double f = CourseRiver.Smoothstep((yEnd + sLen - y) / sLen);
            double up = R.Up(y, Beam);
            P.Add(up + (xEnd - up) * f, y, simEnd + (y - yEnd) * sc - BridgeMargin * WUp(y));
            y -= StepRows;
        }
        P.Add(xEnd, yEnd, simEnd);
        _a = i0; _b = P.Count;
    }

    /// <summary>The simulation holds a boat 1.5 rows off the drawbridge's row while it lifts; a hull longer than that
    /// lies this much further off (behind the simulation, never ahead): the course's y stands for a little more of the
    /// simulation's y about the holds (WUp below the bridge coming up, WDown above it going down).</summary>
    /// (n6 round 5: the simulation now holds a hull clear of the leaf itself: no margin.)
    public double BridgeMargin => 0;

    /// <summary>The simulation's row of a boat lying at waiting place slot: the game's (round 5) its middle, a half length
    /// below the post; the prototype's the waiting row itself.</summary>
    /// <summary>The S in to a post: long for a barge, but begun above the reach's gate (a boat waiting there lies straight).</summary>
    private double PostS(int slot, double len)
    {
        double sl = _k.SLen * (len > 3 ? 2.4 : 1.6);
        if (R.Gate > 0) sl = Math.Max(2.0, Math.Min(sl, R.Gate + len / 2 - 0.3 - R.PostY(slot, len)));
        return sl;
    }

    private double SimPost(int slot, double len) => _k.ByBeam ? R.SimWaitY[slot] + len / 2 : R.SimWaitY[slot];

    private double WUp(double y)
    {
        double d = _k.DrawRow;
        return d < 0 ? 0 : CourseRiver.Smoothstep((y - (d + 1)) / 2) * (1 - CourseRiver.Smoothstep((y - (d + 5.5)) / 3));
    }

    private double WDown(double y)
    {
        double d = _k.DrawRow;
        return d < 0 ? 0 : CourseRiver.Smoothstep((y - (d - 6)) / 2.5) * (1 - CourseRiver.Smoothstep((y - (d + 1)) / 3));
    }

    /// <summary>The simulation's phase changed: add the next piece.</summary>
    public void Enter(BoatPhase phase, int berth)
    {
        var was = Phase;
        Phase = phase;
        if (phase is BoatPhase.Waiting or BoatPhase.Moored) { _a = Math.Max(0, P.Count - 1); _b = P.Count; _hold = true; return; }
        _hold = false;
        if (phase == BoatPhase.Arriving && was == BoatPhase.Waiting && berth >= 0) { PostToBerth(berth); return; }
        if (phase == BoatPhase.Leaving && OutAt < 0) WayOut();
    }

    private void PostToBerth(int k)
    {
        Berth = k;
        int last = P.Count - 1;
        double px = P.X[last], wy = P.Y[last], ws = P.Sim[last];
        double by = R.BerthY[k], bx = R.QuayX(k, Beam), bs = R.SimBerthY[k];
        int i0 = P.Count;
        double y = wy;
        while (y > by + 1e-9)
        {
            double x;
            if (_k.ByBeam)
            {
                // The game's: out from the post into the up lane (clear of a boat at the lower berth), up it, and the S in.
                double lane = R.Up(y, Beam);
                double o = CourseRiver.Smoothstep((wy - y) / 2.5), inn = CourseRiver.Smoothstep((by + _k.SLen - y) / _k.SLen);
                x = px + (lane - px) * o;
                x += (bx - x) * inn;
                // it slips out from the post sideways, bow still up-river (a barge's stern would swing into the bank)
                if (o < 1 && inn <= 0) { P.Add(x, y, ws + (bs - ws) * (wy - y) / (wy - by), -Math.PI / 2); y -= StepRows; continue; }
            }
            else
            {
                double f = CourseRiver.Smoothstep((wy - y) / (wy - by));
                x = px + (bx - px) * f + 0.35 * Math.Sin(Math.PI * f);
            }
            P.Add(x, y, ws + (bs - ws) * (wy - y) / (wy - by));
            y -= StepRows;
        }
        P.Add(bx, by, bs);
        _a = i0 > 0 ? i0 - 1 : i0; _b = P.Count;
        P.Finish();
    }

    private void WayOut()
    {
        int last = P.Count - 1;
        double sx = P.X[last], sy = P.Y[last], ss = P.Sim[last];
        int i0 = last;
        OutAt = last;
        // The game's: it lies bow up-river at the berth until it pushes off (the tangent would look ahead at the push).
        if (_k.ByBeam) P.Head[last] = -Math.PI / 2;
        // A boat longer than the river is wide (a barge: 4.25 cells in a river 4 wide) cannot swing round at all: it
        // drops down stern first with the stream, as barges do on the ebb: it pushes off out into the far lane, bow
        // still up-river, and lets the stream carry it down (the bow held up-river all the way).
        Astern = _k.ByBeam && Length > 3.0;
        int arcEnd;
        if (Astern)
        {
            double xd = R.Down(sy + 1.2, Beam);
            // (round 6: out sideways first, clear of a barge moored at the berth below, as the simulation's boat does;
            // then it drops down)
            for (int k = 1; k <= 30; k++)
            {
                double u = CourseRiver.Smoothstep(Math.Min(1.0, k / 20.0)), v = CourseRiver.Smoothstep(Math.Max(0.0, (k - 20) / 10.0));
                P.Add(sx + (xd - sx) * u, sy + 1.2 * v, ss + 1.2 * k / 30, -Math.PI / 2, 2.2);
            }
            arcEnd = P.Count - 1;
            double ye0 = P.Y[arcEnd], sim0 = ss + 1.2;
            for (double y = ye0 + StepRows; y < R.N + 1.5; y += StepRows)
            {
                // bow up-river along the river (the lane's tangent turned about), so it follows the bends
                double blend = CourseRiver.Smoothstep((y - ye0) / 4.0);
                double x = xd + (R.Down(y, Beam) - xd) * blend, xn = xd + (R.Down(y + 0.5, Beam) - xd) * CourseRiver.Smoothstep((y + 0.5 - ye0) / 4.0);
                P.Add(x, y, sim0 + (y - ye0) + BridgeMargin * WDown(y), Math.Atan2(-0.5, -(xn - x)), _k.VMax);
            }
        }
        else
        {
            for (int k = 1; k <= 10; k++)
            {
                double u = CourseRiver.Smoothstep(k / 10.0);
                P.Add(sx + _k.Push * u, sy, ss + 0.4 * k / 10, -Math.PI / 2, _k.VArc);
            }
            double x0 = sx + _k.Push, xe = R.Down(sy + 1.2, Beam);
            double rad = (xe - x0) / 2, cx = x0 + rad, drift = 1.8;
            const int n = 40;
            for (int k = 1; k <= n; k++)
            {
                double ph = Math.PI * k / n;
                double x = cx - rad * Math.Cos(ph);
                double y = sy - 0.45 * rad * Math.Sin(ph) + drift * CourseRiver.Smoothstep((double)k / n);
                P.Add(x, y, ss + 0.4 + 2.0 * k / n, -Math.PI / 2 + ph, _k.VArc);
            }
            arcEnd = P.Count - 1;
            double ye = P.Y[arcEnd], simE = ss + 2.4;
            for (double y = ye + StepRows; y < R.N + 1.5; y += StepRows)
            {
                double blend = CourseRiver.Smoothstep((y - ye) / 3.0);
                P.Add(xe + (R.Down(y, Beam) - xe) * blend, y, simE + (y - ye) + BridgeMargin * WDown(y));
            }
        }
        _a = i0; _b = P.Count;
        P.Finish();
        OutS = P.S[OutAt]; ArcEndS = P.S[arcEnd];
    }

    /// <summary>One step of dt game seconds toward the simulation's y (the prototype's follow, one tick).</summary>
    public void Step(double dt, double simY, bool gone = false)
    {
        if (P.Count == 0 || dt <= 0) return;
        double tgt = gone ? P.End : P.Target(_a, _b, simY);
        if (_hold && !gone) tgt = P.S[_b - 1];
        Want = Math.Max(tgt, SAlong);
        // Round 4: one hold only, the traffic rule's (RiverBoats.Traffic.cs): HardCap is the stop point of a right of
        // way not yet given (the reach's gate, the drawbridge's stop point, a boat length behind the boat ahead, or where
        // it lies). The boat eases to a stop at it (or as soon as it can, if it is closer than its braking distance).
        bool hard = HardCap < tgt - 1e-9;
        bool brake = false;
        if (hard)
        {
            double stopAt = SAlong + Speed * Speed / (2 * _k.Brake);
            // closer than it can stop: it brakes as hard as it may; else it eases to a stop at the point
            if (HardCap < stopAt - 1e-9) { tgt = Math.Min(tgt, stopAt); brake = true; }
            else tgt = Math.Min(tgt, HardCap);
        }
        Yielding = hard;
        YieldTime = Yielding ? YieldTime + dt : 0;
        HeldFor = hard ? HeldFor + dt : Math.Max(0, HeldFor - dt * 0.5);
        tgt = Math.Max(tgt, SAlong);
        double e = tgt - SAlong;
        P.Point(SAlong, out _, out _, out _, out double vcap);
        double look = SAlong;
        for (int i = 0; i < 8; i++)
        {
            look = Math.Min(P.End, look + 0.25);
            P.Point(look, out _, out _, out _, out double vl);
            vcap = Math.Min(vcap, Math.Sqrt(vl * vl + 2 * _k.Brake * (look - SAlong)));
        }
        double vstop = Math.Sqrt(Math.Max(0.0, 2 * _k.Brake * e));
        // Behind by more than most of its length (it gave way, held at the bridge, or dropped down astern) it sails a little
        // faster to catch up: up to CatchUp cells a second more (0.4 a tick at most).
        double boost = _k.ByBeam ? Math.Clamp((Lag - 0.8 * Length) * 0.6, 0, CatchUp) : 0;
        double vdes = brake ? 0 : Math.Min(vcap * (1 + boost / _k.VMax), Math.Min(vstop, _k.VMax + boost));
        Speed = vdes > Speed ? Math.Min(vdes, Speed + _k.Accel * dt) : Math.Max(vdes, Speed - _k.Brake * dt);
        SAlong = Math.Min(tgt, SAlong + Speed * dt);
        P.Point(SAlong, out double x, out double y, out double h, out _);
        if (_hold && e < 0.05) h = -Math.PI / 2;
        if (_started)
        {
            double dh = BoatPath.Wrap(h - Heading);
            h = Heading + Math.Max(-_k.Turn * dt, Math.Min(_k.Turn * dt, dh));
        }
        _started = true;
        X = x; Y = y; Heading = h; Lag = Want - SAlong;
        if (gone && SAlong >= P.End - 1e-6) Done = true;
    }

    /// <summary>Jump to the target at once (the town was run ahead faster than any boat could follow).</summary>
    /// <summary>n6 round 9: the drawn boat is the simulation's: this follower only carries its pose and phase for the
    /// boat's life on the water (RiverBoats.Life.cs), the landing and the tests. Lag 0; a boat going out goes astern.</summary>
    public void Mirror(int id, double beam, double length, BoatPhase phase, int berth, int slot, double x, double y, double heading, double speed)
    {
        Id = id; Beam = beam; Length = length; Phase = phase; Berth = berth; Slot = slot;
        X = x; Y = y; Heading = heading; Speed = speed; Lag = 0; Yielding = false; Done = false;
        bool outw = phase == BoatPhase.Leaving;
        OutAt = outw ? 0 : -1; Astern = outw; OutS = 0; ArcEndS = 1e-6; SAlong = outw ? 1 : 0;
    }

    public void Resync(double simY)
    {
        if (P.Count == 0) return;
        double tgt = _hold ? P.S[_b - 1] : P.Target(_a, _b, simY);
        SAlong = Math.Max(SAlong, tgt); Speed = 0;
        P.Point(SAlong, out X, out Y, out Heading, out _);
        if (_hold) Heading = -Math.PI / 2;
        _started = true; Lag = 0;
    }

    /// <summary>On its way out now (a boat the simulation sent away before it came alongside first sails on to its berth
    /// or post, and only then out).</summary>
    public bool GoingOut => OutAt >= 0 && SAlong >= OutS - 1e-6;

    /// <summary>0 before the way out, 0..1 through the push-off and the turning arc, 1 after.</summary>
    public double OutProgress => OutAt < 0 ? 0 : Math.Clamp((SAlong - OutS) / Math.Max(1e-6, ArcEndS - OutS), 0, 1);
}
