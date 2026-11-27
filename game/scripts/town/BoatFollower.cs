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

    public BoatFollower(CourseRiver r)
    {
        R = r; _k = r.Shape; P = new BoatPath(_k);
    }

    /// <summary>A new boat (or the first sight of one): its way in, from the simulation's y now.</summary>
    public void Begin(int id, double beam, double length, BoatPhase phase, int berth, int slot, double simY)
    {
        Id = id; Beam = beam; Length = length; Berth = berth; Slot = slot; Phase = phase;
        P.Clear(); OutAt = -1; Done = false; _started = false; Speed = 0; SAlong = 0;
        if (phase == BoatPhase.Leaving)
        {
            // Seen first already leaving (a loaded town): straight down the far lane.
            double y0 = simY;
            for (double y = y0; y < R.N + 1.5; y += StepRows) P.Add(R.Down(y), y, y);
            P.Finish(); _a = 0; _b = P.Count; _hold = false;
            return;
        }
        if (berth >= 0)
            LaneIn(R.BerthY[berth], R.QuayX(berth, beam), Math.Max(simY, R.SimBerthY[berth]), R.SimBerthY[berth]);
        else
            LaneIn(R.WaitY[Math.Max(0, slot)], R.PostX(Math.Max(0, slot), beam, length), Math.Max(simY, R.SimWaitY[Math.Max(0, slot)]), R.SimWaitY[Math.Max(0, slot)]);
        _hold = phase is BoatPhase.Moored or BoatPhase.Waiting;
        if (_hold) _a = P.Count - 1;
        P.Finish();
    }

    private void LaneIn(double yEnd, double xEnd, double yFrom, double simEnd)
    {
        int i0 = P.Count;
        double sc = Math.Abs(yFrom - yEnd) > 1e-9 ? (yFrom - simEnd) / (yFrom - yEnd) : 1;
        double y = yFrom;
        while (y > yEnd + 1e-9)
        {
            double f = CourseRiver.Smoothstep((yEnd + _k.SLen - y) / _k.SLen);
            double up = R.Up(y);
            P.Add(up + (xEnd - up) * f, y, simEnd + (y - yEnd) * sc);
            y -= StepRows;
        }
        P.Add(xEnd, yEnd, simEnd);
        _a = i0; _b = P.Count;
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
            double f = CourseRiver.Smoothstep((wy - y) / (wy - by));
            double bulge = 0.35 * Math.Sin(Math.PI * f);
            P.Add(px + (bx - px) * f + bulge, y, ws + (bs - ws) * (wy - y) / (wy - by));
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
        for (int k = 1; k <= 10; k++)
        {
            double u = CourseRiver.Smoothstep(k / 10.0);
            P.Add(sx + _k.Push * u, sy, ss + 0.4 * k / 10, -Math.PI / 2, _k.VArc);
        }
        double x0 = sx + _k.Push, xe = R.Down(sy + 1.2);
        double rad = (xe - x0) / 2, cx = x0 + rad, drift = 1.8;
        const int n = 40;
        for (int k = 1; k <= n; k++)
        {
            double ph = Math.PI * k / n;
            double x = cx - rad * Math.Cos(ph);
            double y = sy - 0.45 * rad * Math.Sin(ph) + drift * CourseRiver.Smoothstep((double)k / n);
            P.Add(x, y, ss + 0.4 + 2.0 * k / n, -Math.PI / 2 + ph, _k.VArc);
        }
        int arcEnd = P.Count - 1;
        double ye = P.Y[arcEnd], simE = ss + 2.4;
        for (double y = ye + StepRows; y < R.N + 1.5; y += StepRows)
        {
            double blend = CourseRiver.Smoothstep((y - ye) / 3.0);
            P.Add(xe + (R.Down(y) - xe) * blend, y, simE + (y - ye));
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
        double vdes = Math.Min(vcap, Math.Min(vstop, _k.VMax));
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
        X = x; Y = y; Heading = h; Lag = tgt - SAlong;
        if (gone && SAlong >= P.End - 1e-6) Done = true;
    }

    /// <summary>Jump to the target at once (the town was run ahead faster than any boat could follow).</summary>
    public void Resync(double simY)
    {
        if (P.Count == 0) return;
        double tgt = _hold ? P.S[_b - 1] : P.Target(_a, _b, simY);
        SAlong = Math.Max(SAlong, tgt); Speed = 0;
        P.Point(SAlong, out X, out Y, out Heading, out _);
        if (_hold) Heading = -Math.PI / 2;
        _started = true; Lag = 0;
    }

    /// <summary>0 before the way out, 0..1 through the push-off and the turning arc, 1 after.</summary>
    public double OutProgress => OutAt < 0 ? 0 : Math.Clamp((SAlong - OutS) / Math.Max(1e-6, ArcEndS - OutS), 0, 1);
}
