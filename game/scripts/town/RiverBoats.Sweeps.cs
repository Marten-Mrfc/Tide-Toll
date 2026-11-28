using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// n6 round 10 (boats-review-r9 item 2): the barge's two sweeps and the rowboat's oars. Each is pivoted at a rowlock on
/// its own gunwale (inside the hull's outline). <b>Shipped</b> (laid along the gunwale, inside the outline, the blade off
/// the water) whenever the boat is moored, lies at a waiting place or lies still, is in the simulation's landing stretch
/// (or a few rows short of it), or its hull is within a sweep's length of the quay's face or of another hull; shipping
/// and unshipping are eased over game time. Under way the blade's tip stays over water: each side's angle out is the
/// most it may have with the tip inside that row's water (the harbour pool included) and off the quay's face; laid in
/// along the side (angle 0) the tip lies inside the simulation's hull rectangle, which the simulation keeps in the
/// water. Nothing here allocates.
/// </summary>
public partial class RiverBoats
{
    // The barge's sweep (metres, the boat's frame: +Z the bow, y 0 the waterline): rowlock on the gunwale amidships.
    private const float SwLockX = 0.78f, SwLockY = 0.86f, SwLockZ = -0.9f, SwShipX = 0.66f, SwShipSlide = 0.75f;
    private const float SwOut = 2.6f, SwIn = 0.8f, SwBlade = 0.9f, SwPitch = 0.32f, SwWork = 0.6f;
    // The rowboat's oar (rowboat.glb's frame, before the hull's fit scale): rowlock and the blade's tip 2.35 m out.
    private const float OarLockX = 1.15f, OarLockY = 0.96f, OarLockZ = -0.3f, OarReach = 2.35f, OarRest = 0.87f;
    private const float OarShipIn = 0.42f, OarShipFwd = 0.3f;
    /// <summary>A sweep's (an oar's) length outboard, in cells: inside this of the quay's face or another hull, shipped.</summary>
    public static double SweepReach(bool barge) => barge ? 1.3 : 0.75;
    /// <summary>The tips keep this far inside the water's edge (cells).</summary>
    public const double TipMargin = 0.08;

    private Node3D[] _sweepPivL = Array.Empty<Node3D>(), _sweepPivR = Array.Empty<Node3D>();
    private Vector3[] _oarBaseL = Array.Empty<Vector3>(), _oarBaseR = Array.Empty<Vector3>();
    private Vector2[] _tipL = Array.Empty<Vector2>(), _tipR = Array.Empty<Vector2>();

    /// <summary>For tests: how far boat i's sweeps or oars are out (0 shipped, 1 working).</summary>
    public float SweepsOut(int i) => i < _shipShown.Length ? 1f - _shipShown[i] : 0;
    /// <summary>For tests: the drawn blade tips of boat i this frame (map cells).</summary>
    public Vector2 TipShown(int i, int side) => side < 0 ? (i < _tipL.Length ? _tipL[i] : default) : (i < _tipR.Length ? _tipR[i] : default);

    private void BuildSweeps(int n)
    {
        _sweepPivL = new Node3D[n]; _sweepPivR = new Node3D[n];
        _oarBaseL = new Vector3[n]; _oarBaseR = new Vector3[n];
        _tipL = new Vector2[n]; _tipR = new Vector2[n];
        _sweepMesh ??= new BoxMesh { Size = new Vector3(0.12f, 0.12f, SwOut + SwIn - SwBlade), Material = Palette.Matte(Palette.PackedEarth) };
        _bladeMesh ??= new BoxMesh { Size = new Vector3(0.36f, 0.06f, SwBlade), Material = Palette.Matte(Palette.PackedEarth) };
    }

    private void AddSweeps(int i)
    {
        if (_oarL[i] is { } ol) _oarBaseL[i] = ol.Position;
        if (_oarR[i] is { } or) _oarBaseR[i] = or.Position;
        for (int s = -1; s <= 1; s += 2)
        {
            // pivot at the rowlock; the loom runs inboard, the shaft and blade outboard along local -Z
            var pivot = new Node3D { Name = s < 0 ? "SweepL" : "SweepR" };
            float shaft = SwOut + SwIn - SwBlade;
            pivot.AddChild(new MeshInstance3D { Name = "Shaft", Mesh = _sweepMesh, Position = new Vector3(0, 0, SwIn - shaft / 2f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            pivot.AddChild(new MeshInstance3D { Name = "Blade", Mesh = _bladeMesh, Position = new Vector3(0, 0, -SwOut + SwBlade / 2f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            _float[i].AddChild(pivot);
            if (s < 0) _sweepPivL[i] = pivot; else _sweepPivR[i] = pivot;
        }
    }

    /// <summary>Per tick: whether boat i's sweeps or oars should be shipped now.</summary>
    private bool ShipWanted(Town t, int i, BoatView v)
    {
        var f = _f[i];
        bool barge = _barged[i];
        if (v.Phase is BoatPhase.Moored or BoatPhase.Waiting) return true;
        if (f.Speed < 0.2) return true;
        // the landing stretch (the berths and post 0 lie in it), a few rows before it so it is done before it lies
        if (t.InStretchRow(f.Y, f.Length + (barge ? 8 : 5))) return true;
        double reach = SweepReach(barge) + 0.1;
        var rp = t.RiverPlan!;
        // the quay's face (its 9 rows about the berths' middle, the near bank)
        double qc = (rp.BerthY[0] + rp.BerthY[1]) / 2, half = f.Length / 2;
        if (f.Y + half > qc - 4.5 - reach && f.Y - half < qc + 4.5 + reach)
        {
            double face = Town.WestAt(rp, Math.Clamp(f.Y, qc - 4.4, qc + 4.4)) + Town.QuayFace;
            if (f.X - f.Beam - face < reach) return true;
        }
        for (int j = 0; j < _f.Length; j++)
        {
            if (j == i || !_on[j]) continue;
            var g = _f[j];
            double dx = Math.Abs(g.X - f.X) - (g.Beam + f.Beam), dy = Math.Abs(g.Y - f.Y) - (g.Length + f.Length) / 2;
            if (Math.Max(dx, dy) < reach) return true;
        }
        return false;
    }

    /// <summary>The frame: sweeps or oars posed from the shipping (eased) and the stroke, each side's angle out kept so
    /// its blade's tip is over water.</summary>
    private void PoseSweeps(Town t, int i, bool barge, float ship, float stroke, float amp)
    {
        _sweepPivL[i].Visible = barge; _sweepPivR[i].Visible = barge;
        var rp = t.RiverPlan!;
        if (barge)
        {
            float swing = MathF.Sin(stroke * 0.6f) * 0.15f * (1 - ship);
            float x = Mathf.Lerp(SwLockX, SwShipX, ship), z = SwLockZ + SwShipSlide * ship, p = Mathf.Lerp(SwPitch, 0f, ship);
            float reach = SwOut * MathF.Cos(p);
            for (int s = -1; s <= 1; s += 2)
            {
                float want = Math.Max(0f, (SwWork + s * swing) * (1 - ship));
                float a = Room(rp, i, s * x, z, reach, want, s);
                var piv = s < 0 ? _sweepPivL[i] : _sweepPivR[i];
                piv.Position = new Vector3(s * x, SwLockY, z);
                piv.Rotation = new Vector3(-p, -s * a, 0);
                StoreTip(i, s, s * x + s * reach * MathF.Sin(a), z - reach * MathF.Cos(a));
            }
            return;
        }
        if (_oarL[i] is not { } ol || _oarR[i] is not { } or) return;
        float k = _row[i].Scale.X;
        float lift = 0.1f * MathF.Max(0, MathF.Cos(stroke)) * (1 - ship);
        float sw = MathF.Sin(stroke) * amp;
        for (int s = -1; s <= 1; s += 2)
        {
            float lx = s * (OarLockX - OarShipIn * ship), lz = OarLockZ + OarShipFwd * ship;
            float want = Math.Max(0f, (OarRest + sw) * (1 - ship));
            float a = Room(rp, i, lx * k, lz * k, OarReach * k, want, s);
            var oar = s < 0 ? ol : or;
            var basePos = s < 0 ? _oarBaseL[i] : _oarBaseR[i];
            oar.Position = basePos + new Vector3(-s * OarShipIn * ship, 0, OarShipFwd * ship);
            oar.Rotation = new Vector3(lift, s < 0 ? a - OarRest : OarRest - a, 0);
            StoreTip(i, s, (lx + s * OarReach * MathF.Sin(a)) * k, (lz - OarReach * MathF.Cos(a)) * k);
        }
    }

    /// <summary>The largest angle out (0..want) at which the tip of a sweep pivoted at (lx, lz) (metres, the boat's frame)
    /// reaching `reach` lies over water, off the quay's face and the banks by TipMargin.</summary>
    private float Room(RiverPlan rp, int i, float lx, float lz, float reach, float want, int s)
    {
        if (want <= 0f) return 0f;
        if (TipWet(rp, i, lx + s * reach * MathF.Sin(want), lz - reach * MathF.Cos(want))) return want;
        float lo = 0f, hi = want;
        for (int it = 0; it < 7; it++)
        {
            float mid = (lo + hi) / 2f;
            if (TipWet(rp, i, lx + s * reach * MathF.Sin(mid), lz - reach * MathF.Cos(mid))) lo = mid; else hi = mid;
        }
        return lo;
    }

    private void Local(int i, float lx, float lz, out double mx, out double my)
    {
        double h = DrawnHeading[i], sh = Math.Sin(h), ch = Math.Cos(h);
        // the boat's local +X is the map's (sin h, -cos h), its +Z (the bow) (cos h, sin h)
        mx = _boat[i].Position.X / Cell + (lx * sh + lz * ch) / Cell;
        my = _boat[i].Position.Z / Cell + (-lx * ch + lz * sh) / Cell;
    }

    private bool TipWet(RiverPlan rp, int i, float lx, float lz)
    {
        Local(i, lx, lz, out double mx, out double my);
        return Wet(rp, mx, my, TipMargin);
    }

    /// <summary>Whether (x, y) (cells) lies over the water, `margin` inside its edges, off the quay's face (taken a row
    /// further at its ends, so the limit never steps).</summary>
    public static bool Wet(RiverPlan rp, double x, double y, double margin)
    {
        int n = rp.West.Length;
        if (y < 0 || y > n - 1) return true;   // (boats come in over the map's edge)
        double qc = (rp.BerthY[0] + rp.BerthY[1]) / 2;
        double face = Town.QuayFace * Math.Clamp(5.5 - Math.Abs(y - qc), 0.0, 1.0);
        return x > Town.WestAt(rp, y) + face + margin && x < Town.EastAt(rp, y) - margin;
    }

    private void StoreTip(int i, int s, float lx, float lz)
    {
        Local(i, lx, lz, out double mx, out double my);
        var p = new Vector2((float)mx, (float)my);
        if (s < 0) _tipL[i] = p; else _tipR[i] = p;
    }
}
