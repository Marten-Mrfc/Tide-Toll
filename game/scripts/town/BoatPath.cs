using System;

namespace TideToll.Game;

/// <summary>
/// Night 6: one visit's path (tools/mockup/boat_course.py, class Path): points (x, y, the simulation's y it stands for,
/// a fixed heading or NaN, the top speed there). Built in pieces as the visit unfolds (in, to a post, post to berth,
/// out); the arrays are made once per boat and reused, so building a piece allocates nothing.
/// </summary>
public sealed class BoatPath
{
    public const int Capacity = 9000;
    public readonly double[] X = new double[Capacity], Y = new double[Capacity], Sim = new double[Capacity], Head = new double[Capacity];
    public readonly double[] VBase = new double[Capacity], V = new double[Capacity], S = new double[Capacity];
    public int Count;
    private readonly CourseShape _k;

    public BoatPath(CourseShape k) { _k = k; }

    public void Clear() => Count = 0;

    public void Add(double x, double y, double sim, double head = double.NaN, double vmax = -1)
    {
        if (vmax < 0) vmax = _k.VMax;
        if (Count > 0 && Math.Abs(X[Count - 1] - x) < 1e-9 && Math.Abs(Y[Count - 1] - y) < 1e-9) return;
        if (Count >= Capacity) return;
        X[Count] = x; Y[Count] = y; Sim[Count] = sim; Head[Count] = head; VBase[Count] = vmax;
        Count++;
    }

    /// <summary>Distances along the path and the slow-down in bends (radians per cell), over the whole path.</summary>
    public void Finish()
    {
        if (Count == 0) return;
        S[0] = 0;
        for (int i = 1; i < Count; i++) S[i] = S[i - 1] + Hypot(X[i] - X[i - 1], Y[i] - Y[i - 1]);
        for (int i = 0; i < Count; i++)
        {
            int j0 = Math.Max(0, i - 6), j1 = Math.Min(Count - 1, i + 6);
            int a1 = Math.Min(j0 + 1, j1), b0 = Math.Max(j1 - 1, j0);
            double h0 = Math.Atan2(Y[a1] - Y[j0], X[a1] - X[j0]);
            double h1 = Math.Atan2(Y[j1] - Y[b0], X[j1] - X[b0]);
            double dh = Math.Abs(Wrap(h1 - h0));
            double ds = Math.Max(1e-6, S[j1] - S[j0]);
            double k = dh / ds;
            V[i] = Math.Min(VBase[i], Math.Max(1.2, _k.VMax / (1 + 1.2 * k)));
        }
    }

    public static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);

    /// <summary>The angle in (-pi, pi], like Python's (a + pi) % 2pi - pi.</summary>
    public static double Wrap(double a)
    {
        double t = (a + Math.PI) % (2 * Math.PI);
        if (t < 0) t += 2 * Math.PI;
        return t - Math.PI;
    }

    /// <summary>Distance along the path where piece [i0, i1) stands for the simulation's y.</summary>
    public double Target(int i0, int i1, double simy)
    {
        for (int i = i0; i < i1 - 1; i++)
        {
            double a = Sim[i], b = Sim[i + 1];
            double lo = Math.Min(a, b), hi = Math.Max(a, b);
            if (lo - 1e-9 <= simy && simy <= hi + 1e-9 && hi > lo)
            {
                double u = (simy - a) / (b - a);
                return S[i] + u * (S[i + 1] - S[i]);
            }
        }
        if (Math.Abs(simy - Sim[i1 - 1]) < Math.Abs(simy - Sim[i0])) return S[i1 - 1];
        return S[i0];
    }

    /// <summary>The point at distance s: place, heading (the fixed one, or the tangent) and top speed.</summary>
    public void Point(double s, out double x, out double y, out double h, out double v)
    {
        int lo = 0, hi = Count - 1;
        if (hi <= 0) { x = X[0]; y = Y[0]; h = double.IsNaN(Head[0]) ? -Math.PI / 2 : Head[0]; v = V[0]; return; }
        while (hi - lo > 1)
        {
            int m = (lo + hi) >> 1;
            if (S[m] <= s) lo = m; else hi = m;
        }
        double len = S[hi] - S[lo];
        double u = len <= 0 ? 0 : (s - S[lo]) / len;
        x = X[lo] + (X[hi] - X[lo]) * u; y = Y[lo] + (Y[hi] - Y[lo]) * u;
        if (!double.IsNaN(Head[lo]) && !double.IsNaN(Head[hi])) h = Head[lo] + Wrap(Head[hi] - Head[lo]) * u;
        else
        {
            int i0 = Math.Max(0, lo - 2), i1 = Math.Min(Count - 1, hi + 2);
            h = Math.Atan2(Y[i1] - Y[i0], X[i1] - X[i0]);
        }
        v = V[lo] + (V[hi] - V[lo]) * u;
    }

    public double End => Count > 0 ? S[Count - 1] : 0;
}
