using System;

namespace TideToll.Game;

/// <summary>
/// The river as the drawing reads it: the simulation's banks per row (the harbour pool included), its berths and
/// waiting places, the landing's row, and the crossings a waiting boat's post keeps clear of. Units are map cells, y
/// grows down-river (south); the town's (near) bank is the west bank. n6 round 9 (the code review): the drawn course of
/// night 6 (its lanes, pinch, S-bends and the gate) went with the drawn boats' own course; the boats are drawn where
/// the simulation has them.
/// </summary>
public sealed class CourseShape
{
    /// <summary>How far the quay's piles stand into the water (cells; Town.QuayFace) and the room a moored hull keeps
    /// off them (Town.QuayOff).</summary>
    public double QuayFace = 0.35, Clear = 0.14;
    /// <summary>The drawbridge's row (-1: none).</summary>
    public int DrawRow = -1;
    /// <summary>Rows a waiting boat must keep clear of (the crossings below the landing).</summary>
    public int[] ClearRows = Array.Empty<int>();
}

public sealed class CourseRiver
{
    public readonly CourseShape Shape;
    public readonly int N;
    public readonly double[] West, East, WaitY, BerthY;
    public readonly double LandingRow;

    /// <summary>West and east water edges per row (west: first water cell; east: one past the last), the simulation's
    /// berth and waiting rows.</summary>
    public CourseRiver(CourseShape shape, double[] west, double[] east, double[] berthY, double[] waitY, int landingRow)
    {
        Shape = shape; N = west.Length; West = west; East = east; LandingRow = landingRow;
        BerthY = (double[])berthY.Clone(); WaitY = (double[])waitY.Clone();
    }

    /// <summary>Where a waiting boat of this length lies (its centre's row): its bow at its post.</summary>
    public double PostY(int slot, double len) => PostTop(slot, len) + len / 2;

    /// <summary>The row of waiting place slot's mooring post (TownRiverPlan.WaitY): a waiting boat lies with its bow at it.</summary>
    public double PostTop(int slot, double len) => WaitY[slot];

    public double At(double[] arr, double y)
    {
        double f = Math.Min(N - 1.0, Math.Max(0.0, y - 0.5));
        int i = (int)f; int j = Math.Min(N - 1, i + 1); double u = f - i;
        return arr[i] * (1 - u) + arr[j] * u;
    }

    public double WestAt(double y) => At(West, y);
    public double EastAt(double y) => At(East, y);

    public static double Smoothstep(double u) { u = Math.Min(1.0, Math.Max(0.0, u)); return u * u * (3 - 2 * u); }

    /// <summary>An angle brought into [-pi, pi).</summary>
    public static double Wrap(double a)
    {
        double t = (a + Math.PI) % (2 * Math.PI);
        if (t < 0) t += 2 * Math.PI;
        return t - Math.PI;
    }

    /// <summary>The near bank's furthest-out water edge over a hull's length about row y.</summary>
    public double WestMax(double y, double half)
    {
        double m = double.MinValue;
        for (int d = -4; d <= 4; d++) m = Math.Max(m, WestAt(y + d * half / 4));
        return m;
    }
}
