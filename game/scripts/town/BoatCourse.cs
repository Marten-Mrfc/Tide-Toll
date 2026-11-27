using System;

namespace TideToll.Game;

/// <summary>
/// Night 6 (docs/plans/n6/boats-build-sheet.md, item 1): the river a drawn boat sails on, ported from the prototype
/// (tools/mockup/boat_course.py). Plain C#, no engine: sim.tests links this file and checks the port against the
/// prototype's output on the recorded track (docs/plans/n6/mockup/track/). Units are map cells, y grows down-river
/// (south); the town's (near) bank is the west bank. The simulation's y stays the truth for when and how far up-river a
/// boat is; this only says where across the river it lies, and where the drawn berths and mooring posts stand.
/// </summary>
public sealed class CourseShape
{
    public double Smooth = 3.0, UpOff = 0.85, DownOff = 0.95, Pinch = 0.30, PostIn = 0.45, QuayIn = 0.75, SLen = 4.5, Push = 0.45;
    public double VMax = 3.6, VArc = 1.6, Accel = 2.5, Brake = 4.0, Turn = 100 * Math.PI / 180;
    /// <summary>The prototype's pinch only spans the mooring posts; the game's also spans the quay (a moored barge).</summary>
    public bool PinchQuay;
    /// <summary>Half the drawn hull's beam (cells): the prototype puts every boat's centre at PostIn / QuayIn from the
    /// water's edge; the game adds half the beam to the quay's face (piles QuayFace into the water) and to the bank.</summary>
    public bool ByBeam;
    public double QuayFace = 0.35, Clear = 0.14;
    /// <summary>The drawn berths a barge's length apart (sheet: about 9 m) about the simulation's two; the posts too.</summary>
    public double BerthSpread, PostFirst, PostGap;
    /// <summary>The drawbridge's row (-1: none). A boat holding below it while it lifts lies a little further off it
    /// when it is long (a barge), so its hull never lies on the leaf (BoatFollower.BridgeMargin).</summary>
    public int DrawRow = -1;
    /// <summary>Rows a waiting boat must keep clear of (the crossings below the landing).</summary>
    public int[] ClearRows = Array.Empty<int>();

    /// <summary>The numbers of tools/mockup/boat_course.py, unchanged (the port's test).</summary>
    public static CourseShape Prototype() => new();

    /// <summary>The game's: the prototype's speeds and lanes; by the quay and the posts the up lane moves out past the
    /// middle (a moored or waiting barge is 1.4 cells across; a barge moves out further); drawn berths 4.5 cells apart;
    /// waiting boats lie bow to stern below the quay, 4.3 cells apart, never on a crossing.</summary>
    public static CourseShape Game() => new() { Pinch = -0.50, PinchQuay = true, ByBeam = true, BerthSpread = 4.5, PostFirst = 6.8, PostGap = 4.4, SLen = 4.0 };
}

public sealed class CourseRiver
{
    public readonly CourseShape Shape;
    public readonly int N;
    public readonly double[] Mid, West, East, WaitY, BerthY, SimWaitY, SimBerthY;
    public readonly double LandingRow;
    /// <summary>Round 5: the simulation's gate below the landing reach (a boat waiting for the reach lies with its bow
    /// at it; Town.GateOf); 0 when not given. The way across to the far side is done above it, so a boat waiting there
    /// lies straight in its lane.</summary>
    public double Gate;

    /// <summary>courseX, west and east water edges per row (west: first water cell; east: one past the last), the
    /// simulation's berth and waiting rows.</summary>
    public CourseRiver(CourseShape shape, double[] courseX, double[] west, double[] east, double[] berthY, double[] waitY, int landingRow)
    {
        Shape = shape; N = courseX.Length; West = west; East = east; LandingRow = landingRow;
        SimBerthY = berthY; SimWaitY = waitY;
        Mid = new double[N];
        int r = (int)(3 * shape.Smooth);
        for (int y = 0; y < N; y++)
        {
            double s = 0, w = 0;
            for (int k = -r; k <= r; k++)
            {
                int yy = Math.Min(N - 1, Math.Max(0, y + k));
                double g = Math.Exp(-0.5 * (k / shape.Smooth) * (k / shape.Smooth));
                s += g * courseX[yy]; w += g;
            }
            Mid[y] = s / w;
        }
        BerthY = (double[])berthY.Clone(); WaitY = (double[])waitY.Clone();
        if (shape.BerthSpread > 0)
        {
            double c = (berthY[0] + berthY[1]) / 2;
            BerthY[0] = c - shape.BerthSpread / 2; BerthY[1] = c + shape.BerthSpread / 2;
            for (int k = 0; k < WaitY.Length; k++) WaitY[k] = PostY(k, 4.25);
        }
    }

    /// <summary>Where a waiting boat of this length lies (its centre's row): bow to stern below the quay, pushed
    /// down-river past any crossing it would lie on. The prototype: the simulation's waiting place.</summary>
    public double PostY(int slot, double len) => Shape.ByBeam ? PostTop(slot, len) + len / 2 : SimWaitY[slot];

    /// <summary>The row of waiting place slot's mooring post: a boat of this length lies with its bow at it.</summary>
    public double PostTop(int slot, double len)
    {
        // n6 round 5: the simulation's waiting places are the mooring posts (TownRiverPlan.WaitY: the post's row, below
        // the drawbridge, a barge's length apart); a waiting boat lies with its bow at its post.
        if (Shape.ByBeam) return SimWaitY[slot];
        return Clear(LandingRow + Shape.PostFirst + slot * Shape.PostGap, len);
    }

    /// <summary>Rows between a lying boat's stern and the next post.</summary>
    public const double PostRoom = 0.6;

    /// <summary>The first row from <paramref name="top"/> down where a boat of this length lies on no crossing.</summary>
    private double Clear(double top, double len)
    {
        foreach (int r in Shape.ClearRows)
            if (r + 1.3 > top && r - 0.3 < top + len) top = r + 1.3;
        return top;
    }

    public double At(double[] arr, double y)
    {
        double f = Math.Min(N - 1.0, Math.Max(0.0, y - 0.5));
        int i = (int)f; int j = Math.Min(N - 1, i + 1); double u = f - i;
        return arr[i] * (1 - u) + arr[j] * u;
    }

    /// <summary>Off: the clamp's kinks (the banks' edges are whole cells) slowed every boat in the bends.</summary>
    public static bool EdgeClamp = false;
    public double Middle(double y) => At(Mid, y);
    public double WestAt(double y) => At(West, y);
    public double EastAt(double y) => At(East, y);

    public static double Smoothstep(double u) { u = Math.Min(1.0, Math.Max(0.0, u)); return u * u * (3 - 2 * u); }

    public double PinchAt(double y)
    {
        double a = WaitY[0] - 1.5, b = WaitY[WaitY.Length - 1] + 1.5;
        if (Shape.PinchQuay) { a = BerthY[0] - 1.0; b = Gate > 0 ? Gate - 3.5 : WaitY[WaitY.Length - 1] + 2.5; }
        double down = Shape.PinchQuay && Gate > 0 ? 3.0 : 2.5;    // (round 6: a long, easy S across above the gate)
        return Smoothstep((y - (a - 2.5)) / 2.5) * (1 - Smoothstep((y - b) / down));
    }

    public double Up(double y, double beam = 0.38)
    {
        // (round 5: a barge passing a barge moored at the quay keeps clear of it: 0.95 a cell of beam)
        double pinch = Shape.ByBeam ? Shape.Pinch - Math.Max(0, beam - 0.38) * 0.95 : Shape.Pinch;
        double upOff = Shape.ByBeam && beam > 0.5 ? Shape.UpOff * Straight(y) : Shape.UpOff;   // a barge keeps nearer the middle (more so in bends)
        double x = Middle(y) - (upOff + (pinch - upOff) * PinchAt(y));
        // (the game's: at the map's south edge the smoothed middle runs off the water; kept in it there)
        if (Shape.ByBeam && y > N - 12 && EdgeClamp)
        {
            double kept = Math.Min(Math.Max(x, WestMax(y, beam > 0.5 ? 2.1 : 1.05) + beam + Shape.Clear), Middle(y) + 1.0);
            x += (kept - x) * Smoothstep((y - (N - 12)) / 8.0);
        }
        return x;
    }

    /// <summary>The near bank's furthest-out water edge over a hull's length about row y.</summary>
    public double WestMax(double y, double half)
    {
        double m = double.MinValue;
        for (int d = -4; d <= 4; d++) m = Math.Max(m, WestAt(y + d * half / 4));
        return m;
    }
    public double Down(double y, double beam = 0.38) =>
        Middle(y) + (Shape.ByBeam && beam > 0.5 ? Shape.DownOff * Straight(y) : Shape.DownOff);

    /// <summary>1 where the river runs straight, down to 0.35 in its steepest bends (the middle line's slope across a
    /// row): a long hull keeps nearer the middle there, so its bow and stern stay in the water.</summary>
    public double Straight(double y)
    {
        double slope = Math.Abs(Middle(y + 1.5) - Middle(y - 1.5)) / 3.0;
        return Math.Clamp(1.0 - slope * 0.6, 0.7, 1.0);
    }



    /// <summary>The far bank's nearest water edge over a hull's length about row y.</summary>
    public double EastMin(double y, double half)
    {
        double m = double.MaxValue;
        for (int d = -4; d <= 4; d++) m = Math.Min(m, EastAt(y + d * half / 4));
        return m;
    }

    /// <summary>The reach where boats lie (the quay and the posts) and the up lane moves out to pass them.</summary>
    public double ReachTop => BerthY[0] - 3.0;
    /// <summary>Round 4 (the game's): the reach's gate lies below where the S in to the lowest post begins, so a boat
    /// waiting at the gate lies in its lane.</summary>
    public double ReachBottom => WaitY[WaitY.Length - 1] + (Shape.ByBeam ? Math.Max(3.0, Shape.SLen * 2.4 - 2.0) : 3.0);

    public double QuayX(int k, double beam) => WestAt(BerthY[k]) + (Shape.ByBeam ? Shape.QuayFace + beam + Shape.Clear : Shape.QuayIn);

    /// <summary>A post's boat clear of the bank over its whole length (about 2 cells; a barge's 4.25).</summary>
    public double PostX(int slot, double beam, double len)
    {
        double y = PostY(slot, len), m = double.MinValue;
        double half = Shape.ByBeam ? len / 2 : 1.25;
        for (int d = -5; d <= 5; d++) m = Math.Max(m, WestAt(y + d * half / 5));
        return m + (Shape.ByBeam ? beam + Shape.Clear : Shape.PostIn);
    }
}
