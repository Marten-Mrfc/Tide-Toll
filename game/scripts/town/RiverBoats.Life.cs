using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// Night 6 (boats-build-sheet.md, items 2 and 3): a boat alive on the water. Bob, roll and pitch on slow waves (a barge
/// heavier and steadier); a lean into the bends; the rowboat's oars sweeping at a rate that rises with speed, the hull
/// surging a little with each stroke, and shipped along the gunwale while it lies at the quay or a post; the barge's
/// two long sweeps; a V wake that grows with speed and fades in and out; a loaded boat lower in the water, one that
/// gave up riding high; a pennant on a full boat leaving. At the quay: the mooring line out to the bollard and the
/// gangplank down; both come in when leaving can be seen coming (patience nearly out, or one load short of full) or
/// when it leaves. Every change is eased over game time (nothing in one frame at 1x); nothing here allocates.
/// </summary>
public partial class RiverBoats
{
    private float[] _shipShown = Array.Empty<float>();
    private float[] _stroke = Array.Empty<float>(), _ship = Array.Empty<float>(), _wakeA = Array.Empty<float>(), _lean = Array.Empty<float>();
    private float[] _lineA = Array.Empty<float>(), _plankA = Array.Empty<float>(), _pennantA = Array.Empty<float>(), _lastLoad = Array.Empty<float>();
    private double[] _lastHead = Array.Empty<double>();
    private bool[] _postLine = Array.Empty<bool>();
    private int[] _lastLoaded = Array.Empty<int>();
    private MeshInstance3D[] _line = Array.Empty<MeshInstance3D>(), _plank = Array.Empty<MeshInstance3D>(), _pennant = Array.Empty<MeshInstance3D>();
    private static BoxMesh? _sweepMesh;
    private static PrismMesh? _flagMesh;
    private static BoxMesh? _bladeMesh;

    /// <summary>For tests: whether boat i's mooring line and gangplank are out (0..1).</summary>
    public float LineOut(int i) => i < _lineA.Length ? _lineA[i] : 0;
    public float PlankDown(int i) => i < _plankA.Length ? _plankA[i] : 0;

    private void BuildLife(int n)
    {
        _stroke = new float[n]; _ship = new float[n]; _shipShown = new float[n]; _wakeA = new float[n]; _lean = new float[n];
        _lineA = new float[n]; _plankA = new float[n]; _pennantA = new float[n]; _lastLoad = new float[n];
        _lastHead = new double[n]; _lastLoaded = new int[n]; _postLine = new bool[n];
        _oarL = new MeshInstance3D?[n]; _oarR = new MeshInstance3D?[n];
        BuildSweeps(n);
        _line = new MeshInstance3D[n]; _plank = new MeshInstance3D[n]; _pennant = new MeshInstance3D[n];
        _flagMesh ??= new PrismMesh { Size = new Vector3(1.1f, 0.7f, 0.05f), LeftToRight = 0f, Material = Palette.Unlit(Palette.Thatch) };
    }

    private void AddLifeParts(int i)
    {
        // The rowboat's oars: its own parts when the model has them (rowboat.glb nodes oar-l, oar-r).
        var model = _row[i].GetNodeOrNull<Node3D>("Model");
        _oarL[i] = model?.GetNodeOrNull<MeshInstance3D>("OarL");
        _oarR[i] = model?.GetNodeOrNull<MeshInstance3D>("OarR");
        AddSweeps(i);
        _pennant[i] = new MeshInstance3D { Name = "Pennant", Mesh = _flagMesh, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _float[i].AddChild(_pennant[i]);
        _line[i] = new MeshInstance3D { Name = "Line" + i, Mesh = ModelLib.Has("quay-line") ? ModelLib.Mesh("quay-line") : _sweepMesh, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _plank[i] = new MeshInstance3D { Name = "Plank" + i, Mesh = ModelLib.Has("quay-gangplank") ? ModelLib.Mesh("quay-gangplank") : _sweepMesh, Visible = false };
        _fleet.AddChild(_line[i]); _fleet.AddChild(_plank[i]);
    }

    private void ResetLife(int i)
    {
        _stroke[i] = 0; _ship[i] = 0; _shipShown[i] = 0; _wakeA[i] = 0; _lean[i] = 0; _lineA[i] = 0; _plankA[i] = 0; _pennantA[i] = 0;
        _lastHead[i] = _f[i].Heading; _lastLoaded[i] = 0; _lastLoad[i] = 1;
        _line[i].Visible = false; _plank[i].Visible = false; _wake[i].Visible = false; _trailRoot[i].Visible = false; _pennant[i].Visible = false;
    }

    private static float Ease(float v, float to, float rate, double dt) => Mathf.MoveToward(v, to, rate * (float)dt);

    /// <summary>Whether a moored boat's leaving can be seen coming: patience nearly out, or one load short of full.</summary>
    private bool LeavingSoon(int i, BoatView v)
    {
        if (v.Phase != BoatPhase.Moored) return v.Phase == BoatPhase.Leaving;
        return v.Patience < 1.6 || v.Want - v.Loaded <= Math.Max(1f, _lastLoad[i]);
    }

    private void Life(Town t, int i, BoatView v, BoatFollower f, bool live, double dt, float delta)
    {
        bool barge = _barged[i];
        float speed = (float)f.Speed, s01 = Math.Clamp(speed / 3f, 0f, 1f);
        if (live && v.Loaded > _lastLoaded[i]) { _lastLoad[i] = v.Loaded - _lastLoaded[i]; }
        if (live) _lastLoaded[i] = v.Loaded;
        bool lying = live && f.Lag < 0.08 && speed < 0.2 && v.Phase is BoatPhase.Moored or BoatPhase.Waiting;
        // Oars and sweeps: shipped while it lies still, out and sweeping otherwise (holding station: slow strokes).
        // (the ship state is decided per tick, RiverBoats.ShipTick; drawn eased toward it)
        _shipShown[i] = Ease(_shipShown[i], _ship[i], 2.0f, dt);
        float ship = _shipShown[i];
        _stroke[i] = (_stroke[i] + (float)dt * (0.45f + 0.32f * speed) * MathF.Tau) % (MathF.Tau * 64f);
        float sw = MathF.Sin(_stroke[i]), amp = (0.15f + 0.3f * s01) * (1 - ship);
        PoseSweeps(t, i, barge, ship, _stroke[i], amp);
        // Float: bob, roll, pitch; the lean into bends; the draught; the surge of each stroke.
        double turnRate = dt > 0 ? BoatPath.Wrap(f.Heading - _lastHead[i]) / dt : 0;
        _lastHead[i] = f.Heading;
        float leanTo = Math.Clamp((float)(turnRate * speed) * 0.08f, -0.07f, 0.07f);
        _lean[i] = Ease(_lean[i], leanTo, 0.25f, dt);
        float tt = (float)_drv.AnimTime, ph = i * 1.7f;
        float heavy = barge ? 0.45f : 1f;
        float fill = live && v.Want > 0 ? Math.Min(1f, v.Loaded / (float)v.Want) : (f.Phase == BoatPhase.Leaving ? Math.Min(1f, _lastLoaded[i] / Math.Max(1f, v.Want)) : 0);
        float draught = -(barge ? 0.28f : 0.16f) * fill + (f.Phase == BoatPhase.Leaving && fill < 0.999f ? 0.04f : 0);
        float bob = heavy * 0.05f * MathF.Sin(1.3f * tt + ph);
        float surge = barge ? 0 : 0.09f * s01 * sw * (1 - ship);
        _float[i].Position = new Vector3(0, draught + bob, surge);
        _float[i].Rotation = new Vector3(heavy * 0.018f * MathF.Sin(1.1f * tt + ph * 2f), 0, heavy * 0.03f * MathF.Sin(0.9f * tt + ph) + _lean[i]);
        PoseWake(t, i, v, f, live, dt);
        // A pennant on a full boat leaving, at the stern.
        bool full = f.Phase == BoatPhase.Leaving && _lastLoaded[i] >= v.Want && v.Want > 0;
        _pennantA[i] = Ease(_pennantA[i], full ? 1f : 0f, 1.5f, dt);
        _pennant[i].Visible = _pennantA[i] > 0.01f;
        if (_pennant[i].Visible)
        {
            float flap = 0.25f * MathF.Sin(4f * tt + ph);
            _pennant[i].Position = barge ? new Vector3(0, 3.1f, -3.9f) : new Vector3(0, 2.0f, -1.95f);
            // streaming out sideways, lying nearly flat so it shows from above (thatch yellow against the deck)
            _pennant[i].Rotation = new Vector3(-MathF.PI / 2f + 0.25f, MathF.PI / 2f + flap, 0);
            _pennant[i].Scale = Vector3.One * Math.Max(0.01f, _pennantA[i]) * (barge ? 1.6f : 1.1f);
        }
        Moorings(t, i, v, f, live, dt);
    }

    /// <summary>The mooring line from the bow to the berth's bollard, and the gangplank from the gunwale to the quay.</summary>
    private void Moorings(Town t, int i, BoatView v, BoatFollower f, bool live, double dt)
    {
        // A boat waiting for a berth lies on a line to its post.
        bool atPost = live && v.Phase == BoatPhase.Waiting && f.Slot >= 0 && f.Lag < 0.1 && f.Speed < 0.3;
        if (atPost || (f.Phase == BoatPhase.Waiting && _lineA[i] > 0.01f) || (_postLine[i] && _lineA[i] > 0.01f))
        {
            _postLine[i] = true;
            _lineA[i] = Ease(_lineA[i], atPost ? 1f : 0f, 1.2f, dt);
            _plankA[i] = Ease(_plankA[i], 0f, 2f, dt);
            _plank[i].Visible = _plankA[i] > 0.01f;
            _line[i].Visible = _lineA[i] > 0.01f && Landing.PostPoint(f.Slot, out _);
            if (_line[i].Visible && Landing.PostPoint(f.Slot, out var post))
            {
                float h2 = (float)(barge(i) ? BargeLength : RowLength) * Cell / 2f;
                var bow2 = _boat[i].Position + _boat[i].Basis * new Vector3(0, 0.9f, h2 * 0.85f);
                Span(_line[i], bow2, bow2.Lerp(post, _lineA[i]), 1.6f);
            }
            if (_lineA[i] <= 0.01f) _postLine[i] = false;
            return;
        }
        int k = f.Berth;
        bool atQuay = live && k >= 0 && v.Phase == BoatPhase.Moored && f.Lag < 0.1 && f.Speed < 0.3;
        bool soon = LeavingSoon(i, v);
        _lineA[i] = Ease(_lineA[i], atQuay && !soon ? 1f : 0f, soon ? 1.6f : 1.1f, dt);
        _plankA[i] = Ease(_plankA[i], atQuay && !soon && _lineA[i] > 0.6f ? 1f : 0f, soon ? 2.0f : 1.0f, dt);
        _line[i].Visible = _lineA[i] > 0.01f && k >= 0;
        _plank[i].Visible = _plankA[i] > 0.01f && k >= 0;
        if (k < 0 || !Landing.BerthPoints(k, out var bollard, out var edge)) { _line[i].Visible = _plank[i].Visible = false; return; }
        var basis = _boat[i].Basis;
        float half = (float)(barge(i) ? BargeLength : RowLength) * Cell / 2f;
        float beam = (float)(barge(i) ? BargeBeam : RowBeam) * Cell;
        var pos = _boat[i].Position;
        if (_line[i].Visible)
        {
            var bow = pos + basis * new Vector3(-beam * 0.5f, 0.9f, half * 0.8f);
            var end = bow.Lerp(bollard, _lineA[i]);
            Span(_line[i], bow, end, 1.6f);
        }
        if (_plank[i].Visible)
        {
            var side = pos + basis * new Vector3(-beam * 0.9f, barge(i) ? 1.2f : 0.85f, barge(i) ? -0.3f : 0.4f);
            // Raised (standing up from the gunwale) to lying across to the quay's edge.
            // Short: from the gunwale straight across to the quay's face (never a plank over open water: once the gap is
            // wider than a plank it is taken in at once).
            var across = edge - side;
            across.Z = 0;
            float span = across.Length();
            if (span > 2.4f) { _plankA[i] = 0; _plank[i].Visible = false; return; }
            var up = new Vector3(0, Math.Max(0.6f, span), 0);
            var dir = up.Lerp(across, _plankA[i]);
            Span(_plank[i], side, side + dir.Normalized() * Math.Max(0.6f, span), 1f, lengthIs: 2.2f);
        }
    }

    private bool barge(int i) => _barged[i];

    private bool NearAbreast(int i)
    {
        var fi = _f[i];
        for (int j = 0; j < _f.Length; j++)
            if (j != i && _on[j] && Math.Abs(_f[j].Y - fi.Y) < (fi.Length + _f[j].Length) / 2 + 2.0) return true;
        return false;
    }

    /// <summary>A line or plank model laid from a to b (its length along +X in the model, lengthIs metres long).</summary>
    private static void Span(MeshInstance3D mi, Vector3 a, Vector3 b, float thick, float lengthIs = 1f)
    {
        var d = b - a;
        float len = d.Length();
        if (len < 1e-3f) { mi.Visible = false; return; }
        var x = d / len;
        var z = x.Cross(Vector3.Up);
        if (z.LengthSquared() < 1e-6f) z = Vector3.Right.Cross(x);
        z = z.Normalized();
        var y = z.Cross(x);
        mi.Transform = new Transform3D(new Basis(x * (len / lengthIs), y * thick, z * thick), a);
    }
}
