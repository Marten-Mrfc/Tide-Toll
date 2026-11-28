using System;
using TideToll.Sim;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// n6 round 10 (the second picture review): where the ground draws water, worked out once per river plan, so the
/// ground shader (ground.gdshader: river_tex, pool_tex, fair_tex) and the tests read the same edge. Per row:
/// <list type="bullet">
/// <item>the river's own band (RiverX, RiverHalfW) and the harbour pool's far edge (<see cref="TownGround.PoolEdges"/>);</item>
/// <item><b>the harbour</b> (a factor 0..1): from <see cref="HarbourAbove"/> rows above the landing stretch to as many
/// below its end (the berths, the drawbridge's passage, post 0, the pool) the water never dries: it stays to the
/// banks' own edge as at high water, eased into the river's low-water drawing over <see cref="HarbourEase"/> rows at
/// each end (the ford's row included where it falls inside: the boats come first);</item>
/// <item><b>the fairway</b>: the mover's line of each kind (Town.LineAt); at any tide water is drawn at least
/// <see cref="FairHalf"/> each side of it, so a boat on its way is always on water.</item>
/// </list>
/// The shader draws water where the tide's edge (dw) is below 0; <see cref="WaterDist"/> is that same number.
/// </summary>
public sealed class RiverWater
{
    public const float Cell = TownGround.Cell;
    public const double HarbourAbove = 1.0, HarbourEase = 5.0;
    /// <summary>The fairway's half width each side of the mover's line (metres): 0.9 cells.</summary>
    public const float FairHalf = 0.9f * Cell;
    public readonly int N;
    public readonly float[] Cx, Pool, Harbour, LineB, LineR, SimW, SimE;
    /// <summary>n6 round 10, the last fix: per row the across range (metres) every hull can cover there, with
    /// <see cref="NeedRoom"/> each side: on the line (both kinds, at the line's own heading), at every place (both kinds)
    /// and moving sideways between the two. LineB/LineR now hold it (west, east): drawn water at every tide.</summary>
    public const double NeedRoom = 0.1;
    public readonly float HalfW;
    public int FordRowsInHarbour { get; private set; }

    public RiverWater(Town t, RiverPlan rp)
    {
        var map = t.Plan.Map;
        N = map.Size;
        Cx = new float[N]; Harbour = new float[N]; LineB = new float[N]; LineR = new float[N]; SimW = new float[N]; SimE = new float[N];
        HalfW = (float)(map.RiverHalfW * Cell);
        Pool = TownGround.PoolEdges(rp, map);
        double top = t.StretchTop - HarbourAbove, bottom = t.StretchBottom + HarbourAbove;
        for (int y = 0; y < N; y++)
        {
            Cx[y] = map.RiverX[y] * Cell;
            SimW[y] = rp.West[y] * Cell; SimE[y] = rp.East[y] * Cell;
            double r = y + 0.5;
            double h = Math.Clamp(Math.Min(r - (top - HarbourEase), (bottom + HarbourEase) - r) / HarbourEase, 0, 1);
            // (n6 round 10, after game-boats seed 1: the ford's own low-water look is not kept inside the harbour: on seed 1
            // post 0 lies beside the ford and a waiting boat lay on its flat; the ford's shallows still draw over the water)
            if (h > 0 && Math.Abs(r - (rp.FordRow + 0.5)) < 0.5) FordRowsInHarbour++;
            Harbour[y] = (float)h;
            LineB[y] = float.MaxValue; LineR[y] = float.MinValue;
        }
        Needs(rp);
    }

    /// <summary>Every hull footprint the boats can take, rasterised into the per-row ranges: a point at row y counts in
    /// both rows the texture blends there, so the drawn (interpolated) range holds it.</summary>
    private void Needs(RiverPlan rp)
    {
        for (int k = 0; k < 2; k++)
        {
            double hl = TownRulesRiver.BoatLength[k] / 2, hb = TownRulesRiver.BoatHalfBeam[k];
            for (double y = Town.LineY0; y < N + 2; y += 0.05)
            {
                Town.LineDir(rp, k, y, out double ux, out double uy);
                Hull(Town.LineAt(rp, k, y), y, ux, uy, hl, hb);
            }
            foreach (int p in Town.Places(rp))
                for (int f = 0; f <= 20; f++)
                {
                    Town.SidePose(rp, p, k, f / 20.0, out double x, out double y, out double ux, out double uy);
                    Hull(x, y, ux, uy, hl, hb);
                }
        }
        for (int y = 0; y < N; y++)
            if (LineB[y] > LineR[y]) { LineB[y] = LineR[y] = Cx[y]; }
            else { LineB[y] -= (float)(NeedRoom * Cell); LineR[y] += (float)(NeedRoom * Cell); }
    }

    private void Hull(double x, double y, double ux, double uy, double hl, double hb)
    {
        double px = -uy, py = ux;
        for (int a = -10; a <= 10; a++)
            for (int b = -2; b <= 2; b++)
            {
                double ax = hl * a / 10.0, bx = hb * b / 2.0;
                Mark((x + ux * ax + px * bx) * Cell, y + uy * ax + py * bx);
            }
    }

    private void Mark(double xm, double yCells)
    {
        int r0 = (int)Math.Floor(yCells - 0.5);
        for (int r = r0; r <= r0 + 1; r++)
        {
            if (r < 0 || r >= N) continue;
            if (xm < LineB[r]) LineB[r] = (float)xm;
            if (xm > LineR[r]) LineR[r] = (float)xm;
        }
    }

    private static float Row(float[] a, float zMetres)
    {
        float r = zMetres / Cell - 0.5f;
        int n = a.Length;
        int r0 = Math.Clamp((int)MathF.Floor(r), 0, n - 1), r1 = Math.Min(n - 1, r0 + 1);
        float f = Math.Clamp(r - r0, 0f, 1f);
        return a[r0] + (a[r1] - a[r0]) * f;
    }

    /// <summary>The ground shader's water distance at (x, z) metres for this tide drop and the pool's easing in
    /// (pool_k): below 0 is drawn water. Mirrors ground.gdshader's river block line for line.</summary>
    public float WaterDist(float x, float z, float tideDrop, float poolK)
    {
        float cx = Row(Cx, z), pe = Row(Pool, z);
        float east = pe > 0f ? Math.Max(cx + HalfW, cx + HalfW + (pe - cx - HalfW) * poolK) : cx + HalfW;
        float d = Math.Max(cx - HalfW - x, x - east);
        float nw = Row(LineB, z), ne = Row(LineR, z), hr = Row(Harbour, z);
        float dfr = Math.Max(nw - x, x - ne);
        float dneed = Math.Min(dfr, Math.Max(Math.Max(Row(SimW, z) - x, x - Row(SimE, z)), 1000f - 2000f * hr));
        if (poolK > 0f) d = Math.Min(d, dneed);
        float dOwn = MathF.Abs(x - cx) - HalfW;
        float k = SmoothStep(0f, 0.8f, tideDrop);
        float dw = d + (Math.Max(d, dOwn) - d) * k + tideDrop;
        float hb = hr * poolK;
        dw = dw + (d - dw) * hb;
        // (the fairway only within the banks)
        return Math.Min(dw, poolK > 0f ? dfr : dw);
    }

    private static float SmoothStep(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
