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
            for (int y = 0; y < N; y++)
            {
                int own = 0;
                for (int x = N - 1; x >= 0; x--) if (map.Water[y * N + x] != 0) { own = x + 1; break; }
                if (rp.East[y] > own) f[y] = rp.East[y] * Cell;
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

    /// <summary>For tests: how far the pool is shown (0..1).</summary>
    public float PoolShown => _poolK;
}
