using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// n6 round 10 (boats-review-r9 item 4): the wake. A short, soft bow wave (two curved arms from the leading end's
/// shoulders) and a stern trail (a tapering furrow from the trailing end), both laid along the way the boat actually
/// moves (the simulation's last step, not its heading), every edge fading to nothing. They grow and fade with speed and
/// are gone when the boat is moored, waiting or nearly stopped. Clamped to the water: each arm is drawn only as wide,
/// and the trail only as long, as keeps its far points TipMargin inside the banks (the harbour pool included) and off
/// the quay's face. Built once; each frame only sets transforms and the fade (nothing allocates).
/// </summary>
public partial class RiverBoats
{
    // Arms and trail as built: for a hull of unit beam (metres scale with the beam / the length per boat).
    private const float ArmLen = 1.3f, ArmSpread = 0.55f, ArmWidth = 0.3f, TrailLen = 0.55f, TrailWidth = 0.42f;
    private static ArrayMesh? _armMesh, _trailMesh;
    private Node3D[] _wake = Array.Empty<Node3D>();
    private MeshInstance3D[] _armL = Array.Empty<MeshInstance3D>(), _armR = Array.Empty<MeshInstance3D>(), _trail = Array.Empty<MeshInstance3D>();
    private Node3D[] _trailRoot = Array.Empty<Node3D>();

    /// <summary>For tests: whether boat i's wake shows, and its fade (0..1).</summary>
    public bool Moving(int i) => i < _wake.Length && _wake[i].Visible;
    public float WakeShown(int i) => i < _wakeA.Length ? _wakeA[i] : 0;

    private void BuildWake(int n)
    {
        _wake = new Node3D[n]; _armL = new MeshInstance3D[n]; _armR = new MeshInstance3D[n];
        _trail = new MeshInstance3D[n]; _trailRoot = new Node3D[n]; _wakeDir = new float[n];
        _armMesh ??= Strip(arm: true);
        _trailMesh ??= Strip(arm: false);
    }

    private void AddWake(int i)
    {
        var off = GeometryInstance3D.ShadowCastingSetting.Off;
        var root = new Node3D { Name = "Wake", Visible = false };
        _armL[i] = new MeshInstance3D { Name = "ArmL", Mesh = _armMesh, CastShadow = off };
        _armR[i] = new MeshInstance3D { Name = "ArmR", Mesh = _armMesh, CastShadow = off };
        root.AddChild(_armL[i]); root.AddChild(_armR[i]);
        var tr = new Node3D { Name = "Trail", Visible = false };
        _trail[i] = new MeshInstance3D { Name = "Furrow", Mesh = _trailMesh, CastShadow = off };
        tr.AddChild(_trail[i]);
        _boat[i].AddChild(root);
        _boat[i].AddChild(tr);
        _trailRoot[i] = tr;
        _wake[i] = root;
    }

    /// <summary>The frame's wake for boat i (after the hull is posed).</summary>
    private void PoseWake(Town t, int i, BoatView v, BoatFollower f, bool live, double dt)
    {
        bool barge = _barged[i];
        double vx = v.X - v.PrevX, vy = v.Y - v.PrevY;
        double speed = live ? Math.Sqrt(vx * vx + vy * vy) / TownRules.Dt : 0;
        bool still = !live || v.Phase is BoatPhase.Moored or BoatPhase.Waiting || speed < 0.3;
        float target = still ? 0f : Math.Clamp((float)(speed - 0.3) / 2.7f, 0f, 1f);
        // (fades out faster than it comes in; over game time, so never in one frame)
        _wakeA[i] = Ease(_wakeA[i], target, target < _wakeA[i] ? 1.2f : 0.8f, dt);
        var wk = _wake[i];
        wk.Visible = _wakeA[i] > 0.02f;
        _trailRoot[i].Visible = wk.Visible;
        if (!wk.Visible) return;
        float a = _wakeA[i];
        // the way it moves in the boat's own frame (kept from the last step while it slows to a stop)
        double h = DrawnHeading[i];
        if (speed > 0.05)
        {
            double lz = vx * Math.Cos(h) + vy * Math.Sin(h), lx = vx * Math.Sin(h) - vy * Math.Cos(h);
            _wakeDir[i] = (float)Math.Atan2(lx, lz);
        }
        float psi = _wakeDir[i];
        float half = (float)(barge ? BargeLength : RowLength) * Cell / 2f, beam = (float)(barge ? BargeBeam : RowBeam) * Cell * 2f;
        float lead = MathF.Cos(psi) >= 0 ? 1f : -1f;
        var rp = t.RiverPlan!;
        // the bow wave at the leading end's shoulders, its arms back along the way it moves
        var dir = new Vector3(MathF.Sin(psi), 0, MathF.Cos(psi));
        wk.Position = new Vector3(0, 0, lead * half * 0.82f);
        wk.Rotation = new Vector3(0, psi, 0);
        float len = beam * ArmLen * (0.55f + 0.45f * a);
        for (int s = -1; s <= 1; s += 2)
        {
            var arm = s < 0 ? _armL[i] : _armR[i];
            // as wide as the water lets it: its outer end and middle inside the banks
            float w = 1f;
            if (!ArmWet(rp, i, wk.Position, psi, s, beam, len))
            {
                float lo = 0f, hi = 1f;
                for (int it = 0; it < 7; it++) { float mid = (lo + hi) / 2f; if (ArmWet(rp, i, wk.Position, psi, s, beam * mid, len)) lo = mid; else hi = mid; }
                w = lo;
            }
            arm.Visible = w > 0.02f;
            arm.Scale = new Vector3(s * beam * Math.Max(0.01f, w), 1, len);
            arm.Transparency = 1f - 0.8f * a;
        }
        // the trail from the trailing end, a little over half the hull long at full way
        var tr = _trailRoot[i];
        var start = new Vector3(0, 0, -lead * half * 0.9f);
        tr.Position = start;
        tr.Rotation = new Vector3(0, psi, 0);
        float tl = 2f * half * TrailLen * (0.35f + 0.65f * a);
        if (!PointWet(rp, i, start - dir * tl))
        {
            float lo = 0f, hi = tl;
            for (int it = 0; it < 7; it++) { float mid = (lo + hi) / 2f; if (PointWet(rp, i, start - dir * mid)) lo = mid; else hi = mid; }
            tl = lo;
        }
        _trail[i].Visible = tl > 0.05f;
        _trail[i].Scale = new Vector3(beam, 1, Math.Max(0.01f, tl));
        _trail[i].Transparency = 1f - 0.7f * a;
    }

    private float[] _wakeDir = Array.Empty<float>();

    private bool PointWet(RiverPlan rp, int i, Vector3 local)
    {
        Local(i, local.X, local.Z, out double mx, out double my);
        return Wet(rp, mx, my, TipMargin);
    }

    /// <summary>An arm of side s (its root at `at` in the boat's frame, turned psi) of lateral size sx and length len: its
    /// outer end and middle over water.</summary>
    private bool ArmWet(RiverPlan rp, int i, Vector3 at, float psi, int s, float sx, float len)
    {
        float c = MathF.Cos(psi), sn = MathF.Sin(psi);
        for (int k = 1; k <= 2; k++)
        {
            float u = k / 2f;
            // the arm's outer edge at u (the strip's shape below): x = s * (spread * u^0.7 + width), z = -u
            float ax = s * sx * (ArmSpread * MathF.Pow(u, 0.7f) + ArmWidth * (0.4f + 0.6f * u)), az = -u * len;
            var p = at + new Vector3(ax * c + az * sn, 0, -ax * sn + az * c);
            if (!PointWet(rp, i, p)) return false;
        }
        return true;
    }

    /// <summary>A soft strip flat on the water, Paper with alpha 0 at every edge. arm: one bow-wave arm for unit beam
    /// and unit length (local +X outward, -Z back), curving out; else the trail, unit length along -Z, tapering.</summary>
    private static ArrayMesh Strip(bool arm)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int seg = 8;
        const float y = 0.06f;
        var p = Palette.Paper;
        var pts = new Vector3[(seg + 1) * 3];
        var al = new float[(seg + 1) * 3];
        for (int k = 0; k <= seg; k++)
        {
            float u = k / (float)seg;
            float peak = arm ? 0.85f * MathF.Pow(1 - u, 1.4f) * Math.Min(1f, 0.45f + 4f * u) : 0.6f * MathF.Pow(1 - u, 1.2f) * Math.Min(1f, 0.3f + 3f * u);
            float x0, x1;
            if (arm)
            {
                float inner = ArmSpread * MathF.Pow(u, 0.7f), w = ArmWidth * (0.4f + 0.6f * u);
                x0 = inner - w * 0.15f; x1 = inner + w;
            }
            else
            {
                float w = TrailWidth * (1 - 0.75f * u);
                x0 = -w; x1 = w;
            }
            float z = -u;
            pts[k * 3] = new Vector3(x0, y, z); al[k * 3] = 0f;
            pts[k * 3 + 1] = new Vector3(arm ? x0 + (x1 - x0) * 0.3f : 0f, y, z); al[k * 3 + 1] = peak;
            pts[k * 3 + 2] = new Vector3(x1, y, z); al[k * 3 + 2] = 0f;
        }
        al[1] *= arm ? 1f : 0f;          // (the trail starts from nothing under the stern; the bow wave at its strongest)
        al[seg * 3 + 1] = 0f;            // (both end in nothing)
        for (int k = 0; k < seg; k++)
            for (int c = 0; c < 2; c++)
            {
                int a0 = k * 3 + c, a1 = a0 + 1, b0 = a0 + 3, b1 = b0 + 1;
                foreach (int q in new[] { a0, b0, b1, a0, b1, a1 })
                {
                    st.SetColor(new Color(p, al[q]));
                    st.AddVertex(pts[q]);
                }
            }
        var mesh = st.Commit();
        mesh.SurfaceSetMaterial(0, new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        });
        return mesh;
    }
}
