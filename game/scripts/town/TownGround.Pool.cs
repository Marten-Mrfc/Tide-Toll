using System;
using System.Runtime.InteropServices;
using Godot;
using TideToll.Sim;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// n6 round 9: the harbour pool drawn as water. The plan carves cells on the far (east) bank beside the quay and post 0
/// (RiverPlan.Pool; TownRiverHarbour); the ground shader's river is a centre line and a half width a row, so the pool is
/// a second row texture: the far water edge (metres) in the rows the pool moves out, 0 elsewhere. It eases in over
/// <see cref="PoolEase"/> seconds when the second age's plan appears (at once in a loaded town).
/// </summary>
public partial class TownGround
{
    public const float PoolEase = 2.5f;
    private RiverPlan? _poolPlan;
    private float _poolK;
    private static readonly StringName PoolTexS = "pool_tex", PoolKS = "pool_k";

    private void SetPool(RiverPlan? rp, MapData map)
    {
        var bytes = new byte[N * 4];
        var f = MemoryMarshal.Cast<byte, float>(bytes.AsSpan());
        if (rp != null)
        {
            var e = PoolEdges(rp, map);
            for (int y = 0; y < N && y < e.Length; y++) f[y] = e[y];
        }
        Material.SetShaderParameter(PoolTexS, ImageTexture.CreateFromImage(Image.CreateFromData(1, N, false, Image.Format.Rf, bytes)));
    }

    /// <summary>Per frame: the pool's texture for this town's plan, and its easing in.</summary>
    private void UpdatePool(Town town, float delta)
    {
        var rp = town.InRiverAge ? town.RiverPlan : null;
        if (!ReferenceEquals(rp, _poolPlan))
        {
            bool loaded = _poolPlan == null && rp != null && town.Time - town.RiverStartTime > 5;
            _poolPlan = rp;
            SetPool(rp, town.Plan.Map);
            _poolK = rp == null ? 0 : loaded ? 1 : 0;
            Material.SetShaderParameter(PoolKS, _poolK);
        }
        if (rp != null && _poolK < 1)
        {
            _poolK = Math.Min(1, _poolK + delta / PoolEase);
            Material.SetShaderParameter(PoolKS, _poolK);
        }
    }

    /// <summary>Curvature of the pool's drawn edge: a carved row's edge falls off this many metres a row squared
    /// toward its neighbours, so the staircase of carved cells is one eased line and its ends run into the river's bank.</summary>
    public const float PoolEase2 = 0.6f;
    private const int PoolReach = 4;

    /// <summary>n6 round 10 (review r9 item 9): the pool's far water edge per row (metres) as the ground draws it: the
    /// carved edge (RiverPlan.East where it lies beyond the map's own water), dilated by a parabola
    /// (<see cref="PoolEase2"/>), never inside the carved cells (the boats' water) nor inside the river's own drawn edge
    /// (RiverX + RiverHalfW); the river's own edge in the rows next to the pool (so the texture's filtering runs into it),
    /// 0 elsewhere. The reeds read the same edge (RiverBanks).</summary>
    public static float[] PoolEdges(RiverPlan rp, MapData map)
    {
        int n = map.Size;
        var e = new float[n];
        var target = new float[n];
        var own = new float[n];
        bool any = false;
        for (int y = 0; y < n; y++)
        {
            int ownCell = 0;
            for (int x = n - 1; x >= 0; x--) if (map.Water[y * n + x] != 0) { ownCell = x + 1; break; }
            own[y] = (float)((map.RiverX[y] + map.RiverHalfW) * Cell);
            target[y] = rp.East[y] > ownCell ? Math.Max(own[y], rp.East[y] * Cell) : float.MinValue;
            any |= rp.East[y] > ownCell;
        }
        if (!any) return e;
        for (int y = 0; y < n; y++)
        {
            float best = float.MinValue;
            for (int k = -PoolReach; k <= PoolReach; k++)
            {
                int j = y + k;
                if (j < 0 || j >= n || target[j] == float.MinValue) continue;
                best = Math.Max(best, target[j] - PoolEase2 * k * k);
            }
            if (best == float.MinValue) continue;
            e[y] = Math.Max(best, own[y]);
        }
        return e;
    }

    /// <summary>The pool's drawn far edge at z (metres; linear between row middles as the shader reads it), 0 where
    /// there is none.</summary>
    public static float PoolEdgeAt(float[] edges, float z)
    {
        float r = z / Cell - 0.5f;
        int n = edges.Length;
        if (n == 0) return 0;
        int r0 = Math.Clamp((int)MathF.Floor(r), 0, n - 1), r1 = Math.Min(n - 1, r0 + 1);
        float f = Math.Clamp(r - r0, 0f, 1f);
        if (edges[r0] <= 0 || edges[r1] <= 0) return Math.Max(edges[r0], edges[r1]) > 0 && (f < 0.5f ? edges[r0] : edges[r1]) > 0 ? (f < 0.5f ? edges[r0] : edges[r1]) : 0;
        return edges[r0] + (edges[r1] - edges[r0]) * f;
    }

    /// <summary>For tests: how far the pool is shown (0..1).</summary>
    public float PoolShown => _poolK;
}
