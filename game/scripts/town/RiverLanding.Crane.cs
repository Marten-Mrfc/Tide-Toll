using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// Night 6 (boats-build-sheet.md, item 5; boats-design.md part D): loading you can see. Each load the simulation puts
/// aboard (a boat's Loaded rising) goes aboard in the picture: by the crane when the town has one (Town.CraneFactor
/// above 1): a lift per load, the net taken up from the yard, swung over the boat's hold, lowered, released, the jib
/// swung back; the treadwheel turns while the hook moves and stands still when there is nothing to load. A lift takes
/// what is waiting when it starts, so when loads come faster than a swing the net carries more: it is never behind by
/// more than one lift, and it never lifts an empty net. Each crane step bought shows: a longer jib and a bigger net.
/// Without a crane each load crosses from the quay's edge to the hold in a short arc (by hand). Real time (the frame's
/// delta), so a fast-forwarded town does not spin it; the counts (<see cref="UnitsSeen"/> and the rest) are exact.
/// </summary>
public partial class RiverLanding
{
    public const float LiftSeconds = 3.2f, HandSeconds = 0.8f, CraneScale = 1.15f;
    private Node3D? _crane, _jib, _rope, _net, _wheel, _hand;
    private Vector3 _craneAt;
    private int[] _ldId = Array.Empty<int>(), _ldLoaded = Array.Empty<int>();
    private readonly int[] _pending = new int[2];
    // (n6 round 10: whose visit the loads waiting at each berth, and the load in the air, belong to: the boat's id)
    private readonly int[] _pendingId = { -1, -1 };
    private int _liftBerth = -1, _liftUnits, _liftSlot = -1, _liftId = -1;
    private float _liftU, _yaw, _radius = 4f, _hookY = 3f, _netA, _wheelA, _restYaw;
    private bool _craneOn;
    private Good _liftGood;

    /// <summary>For tests: loads seen going aboard, loads put aboard by lifts or by hand, waiting, in the air now, lifts made.</summary>
    public long UnitsSeen { get; private set; }
    public long UnitsDone { get; private set; }
    public int UnitsPending => _pending[0] + _pending[1];
    public int UnitsInFlight => _liftBerth >= 0 ? _liftUnits : 0;
    public int Lifts { get; private set; }
    /// <summary>Loads the simulation put aboard a boat that left (or was never drawn at its berth) before a lift took them.</summary>
    public long UnitsUnseen { get; private set; }
    public int EmptyLifts { get; private set; }
    public bool CraneShown => _crane != null && _crane.Visible;
    public bool CraneWorking => _liftBerth >= 0 && _craneOn;
    public float WheelAngle => _wheelA;
    /// <summary>n6 round 10: loads the simulation has put aboard the boat at berth k that have not yet landed in its
    /// hold in the picture (waiting on the quay or in the air): the boat's drawn cargo leaves them out, so a load is
    /// seen to land in the hold.
    /// Only the moored boat's own visit counts: loads left from the boat before at that berth, or still in the air when
    /// it left, are never this boat's.</summary>
    public int Unlanded(int k)
    {
        if (k < 0 || k > 1) return 0;
        int id = MooredId(_drv.Town, k);
        if (id < 0) return 0;
        return (_pendingId[k] == id ? _pending[k] : 0) + (_liftBerth == k && _liftId == id ? _liftUnits : 0);
    }

    /// <summary>The id of the boat the simulation has moored at berth k, or -1.</summary>
    private static int MooredId(Town t, int k)
    {
        for (int i = 0; i < t.BoatCount; i++) { var v = t.Boat(i); if (v.Phase == BoatPhase.Moored && v.Berth == k) return v.Id; }
        return -1;
    }

    private void BuildCrane(Town t)
    {
        _crane = null;
        const string m = "quay-crane";
        float deckX = _edge + FaceOut - 2.0f;
        _craneAt = new Vector3(deckX + 1.25f, 0, _cz);
        if (ModelLib.HasPart(m, "base") && ModelLib.HasPart(m, "jib") && ModelLib.HasPart(m, "net"))
        {
            _crane = new Node3D { Name = "QuayCrane", Position = _craneAt, Scale = Vector3.One * CraneScale, Visible = false };
            _crane.AddChild(ModelLib.PartInstance(m, "base", "Base"));
            _jib = ModelLib.PartInstance(m, "jib", "Jib");
            _crane.AddChild(_jib);
            _rope = ModelLib.PartInstance(m, "rope", "Rope");
            _crane.AddChild(_rope);
            _net = ModelLib.PartInstance(m, "net", "Net");
            _crane.AddChild(_net);
            _root!.AddChild(_crane);
            if (ModelLib.HasPart("quay-treadwheel", "wheel"))
            {
                // Night 6 (review): on the deck's land side north of the base, its wheel's face toward the camera (south).
                var tw = new Node3D { Name = "Treadwheel", Position = new Vector3(deckX + 0.3f, 0.45f, _cz - 2.9f), Rotation = new Vector3(0, MathF.PI / 2f, 0) };
                tw.AddChild(ModelLib.PartInstance("quay-treadwheel", "frame", "Frame"));
                _wheel = ModelLib.PartInstance("quay-treadwheel", "wheel", "Wheel");
                tw.AddChild(_wheel);
                _crane.AddChild(tw);
                tw.Position = (tw.Position - _craneAt) / CraneScale;
                tw.Scale = Vector3.One / CraneScale;
            }
        }
        // By hand: one load in the air at a time per lift of the arm (the good's own load model).
        _hand = new Node3D { Name = "Hand", Visible = false };
        _root!.AddChild(_hand);
        var yard = StackAt(Good.Grain) - _craneAt;
        // n6 round 10 (review r9 item 5): the jib rests over the yard on the land side, never along the quay over a berth:
        // toward the yard, but within 35 degrees of straight inland (yaw pi: the tip at -X, away from the water)
        float toYard = MathF.Atan2(-yard.Z, yard.X);
        _restYaw = MathF.PI + Math.Clamp(Mathf.Wrap(toYard - MathF.PI, -MathF.PI, MathF.PI), -0.61f, 0.61f);
        _yaw = _restYaw;
    }

    /// <summary>The jib's pitch that puts its tip at radius r (crane model units): tip (5, 4.6) about the turntable.</summary>
    private static float PitchFor(float r)
    {
        const float a = 6.7948f, d = 0.7437f;          // |(5, 4.6)|, atan2(4.6, 5)
        return MathF.Acos(Math.Clamp(r / a, 0.3f, 0.99f)) - d;
    }

    private void CraneFrame(Town t, float delta)
    {
        int n = t.BoatCount;
        if (_ldId.Length != n) { _ldId = new int[n]; _ldLoaded = new int[n]; for (int i = 0; i < n; i++) _ldId[i] = -1; }
        // New loads aboard: the simulation's count rises while a boat is moored.
        for (int i = 0; i < n; i++)
        {
            var v = t.Boat(i);
            if (v.Id != _ldId[i]) { _ldId[i] = v.Id; _ldLoaded[i] = v.Loaded; continue; }
            if (v.Loaded > _ldLoaded[i])
            {
                int d = v.Loaded - _ldLoaded[i];
                UnitsSeen += d;
                int k = _boats.Follower(i)?.Berth ?? -1;
                k = k == 1 ? 1 : 0;
                // (a new visit at this berth: what waited for the boat before went aboard it unseen)
                if (_pendingId[k] != v.Id) { UnitsUnseen += _pending[k]; _pending[k] = 0; _pendingId[k] = v.Id; }
                _pending[k] += d;
            }
            _ldLoaded[i] = v.Loaded;
        }
        _craneOn = t.CraneFactor > 1.0001 && _crane != null;
        if (_crane != null) _crane.Visible = _craneOn;
        int steps = (int)Math.Round((t.CraneFactor - 1) / TownRulesRiver.CraneStep);
        // Night 6 (review): loads go aboard only a boat lying alongside: what the simulation took before the drawn boat
        // lies at its berth waits on the quay; if the boat goes before it is lifted, it is counted as gone aboard unseen.
        for (int k = 0; k < 2; k++)
        {
            if (_pending[k] <= 0) continue;
            int sl = SlotAt(t, k);
            // (gone, or another boat at the berth: the loads belonged to the boat that left)
            if (sl < 0 || t.Boat(sl).Id != _pendingId[k]) { UnitsUnseen += _pending[k]; _pending[k] = 0; }
        }
        int ready = -1;
        for (int k = 0; k < 2 && ready < 0; k++) if (_pending[k] > 0 && Alongside(t, k)) ready = k;
        if (_liftBerth < 0 && ready >= 0)
        {
            _liftBerth = ready;
            _liftUnits = _pending[_liftBerth]; _pending[_liftBerth] = 0;
            _liftSlot = SlotAt(t, _liftBerth);
            _liftId = _pendingId[_liftBerth];
            _liftGood = _liftSlot >= 0 ? t.Boat(_liftSlot).Good : Good.Grain;
            _liftU = 0;
            Lifts++;
            if (_liftUnits <= 0) EmptyLifts++;
        }
        if (_craneOn) Crane(delta, steps); else Hand(delta);
    }

    /// <summary>Whether the boat at berth k lies alongside (drawn at its berth, stopped, line out).</summary>
    private bool Alongside(Town t, int k)
    {
        int i = SlotAt(t, k);
        if (i < 0) return false;
        var f = _boats.Follower(i)!;
        return f.Phase == BoatPhase.Moored && f.Speed < 0.3;
    }

    private int SlotAt(Town t, int k)
    {
        for (int i = 0; i < t.BoatCount; i++) if (_boats.Follower(i) is { } f && f.Berth == k && _boats.Drawn(i)) return i;
        return -1;
    }

    private Vector3 HoldAt(int k)
    {
        if (_liftSlot >= 0 && _boats.Drawn(_liftSlot)) { var s = _boats.Shown(_liftSlot); return new Vector3(s.X * Cell, 0, s.Y * Cell); }
        BerthPoints(k, out _, out var edge);
        return edge + new Vector3(1.5f, 0, 0);
    }

    private void Finish()
    {
        UnitsDone += _liftUnits;
        _liftBerth = -1; _liftUnits = 0; _liftSlot = -1; _liftId = -1;
    }

    private void Crane(float delta, int steps)
    {
        var jib = _jib!; var rope = _rope!; var net = _net!;
        jib.Scale = new Vector3(1f + 0.05f * Math.Max(0, steps - 1), 1, 1);
        float yard = 4.2f, yardYaw = _restYaw;
        float tipH(float r) { float th = PitchFor(r); return 0.85f + 5f * MathF.Sin(th) + 4.6f * MathF.Cos(th); }
        float wantYaw = yardYaw, wantR = yard, wantHook, wheelSpeed = 0;
        float netTo = 0;
        if (_liftBerth >= 0)
        {
            _liftU += delta / LiftSeconds;
            var hold = (HoldAt(_liftBerth) - _crane!.Position) / CraneScale;
            float holdYaw = MathF.Atan2(-hold.Z, hold.X), holdR = Math.Clamp(new Vector2(hold.X, hold.Z).Length(), 2.6f, 6.2f);
            float u = _liftU, high = tipH(yard) - 1.4f;
            if (u < 0.15f) { wantHook = Mathf.Lerp(high, 1.35f, u / 0.15f); wheelSpeed = -1; }
            else if (u < 0.2f) { wantHook = 1.35f; netTo = 1; }
            else if (u < 0.35f) { wantHook = Mathf.Lerp(1.35f, high, (u - 0.2f) / 0.15f); netTo = 1; wheelSpeed = 1; }
            else if (u < 0.6f)
            {
                float s = (float)CourseRiver.Smoothstep((u - 0.35f) / 0.25f);
                wantYaw = yardYaw + Mathf.Wrap(holdYaw - yardYaw, -MathF.PI, MathF.PI) * s; wantR = Mathf.Lerp(yard, holdR, s); wantHook = high; netTo = 1;
            }
            else if (u < 0.72f) { wantYaw = holdYaw; wantR = holdR; wantHook = Mathf.Lerp(high, 1.9f, (u - 0.6f) / 0.12f); netTo = 1; wheelSpeed = -1; }
            else if (u < 0.78f) { wantYaw = holdYaw; wantR = holdR; wantHook = 1.9f; netTo = 0; }
            else
            {
                float s = (float)CourseRiver.Smoothstep((u - 0.78f) / 0.22f);
                wantYaw = holdYaw + Mathf.Wrap(yardYaw - holdYaw, -MathF.PI, MathF.PI) * s; wantR = Mathf.Lerp(holdR, yard, s); wantHook = Mathf.Lerp(1.9f, high, s); wheelSpeed = 1;
            }
        }
        else wantHook = tipH(yard) - 1.4f;
        if (_liftBerth >= 0 && _liftU >= 1f) { Finish(); wheelSpeed = 0; }
        // Eased toward the lift's pose (a new lift starts where the last one left the jib).
        _yaw += Mathf.Wrap(wantYaw - _yaw, -MathF.PI, MathF.PI) * Math.Min(1f, delta * 8f);
        _radius += (wantR - _radius) * Math.Min(1f, delta * 8f);
        _hookY += (wantHook - _hookY) * Math.Min(1f, delta * 10f);
        _netA = Mathf.MoveToward(_netA, netTo, delta * 6f);
        _wheelA = (_wheelA + wheelSpeed * delta * 2.2f) % MathF.Tau;
        if (_wheel != null) _wheel.Rotation = new Vector3(_wheelA, 0, 0);
        float th = PitchFor(_radius / jib.Scale.X);
        jib.Rotation = new Vector3(0, _yaw, th);
        float r = _radius, h = tipH(_radius / jib.Scale.X);
        var tip = new Vector3(r * MathF.Cos(_yaw), h - 0.1f, -r * MathF.Sin(_yaw));
        rope.Position = tip;
        float len = Math.Max(0.2f, tip.Y - _hookY);
        rope.Scale = new Vector3(1, len, 1);
        net.Position = new Vector3(tip.X, _hookY, tip.Z);
        float big = 1.5f + 0.1f * Math.Max(0, steps - 1) + 0.12f * MathF.Sqrt(Math.Max(1, _liftUnits));
        net.Scale = Vector3.One * Math.Max(0.02f, big * _netA);
        net.Visible = _netA > 0.01f;
    }

    private void Hand(float delta)
    {
        var hand = _hand!;
        if (_liftBerth < 0) { hand.Visible = false; return; }
        _liftU += delta / HandSeconds;
        BerthPoints(_liftBerth, out _, out var edge);
        var from = edge + new Vector3(-0.6f, 0.9f, 0);
        var to = HoldAt(_liftBerth) + new Vector3(0, 0.6f, 0);
        float u = Math.Min(1f, _liftU);
        var p = from.Lerp(to, u) + new Vector3(0, 0.8f * MathF.Sin(MathF.PI * u), 0);
        if (_handGood != _liftGood || hand.GetChildCount() == 0) SetHand(_liftGood);
        hand.Position = p;
        hand.Visible = true;
        if (_liftU >= 1f) { Finish(); hand.Visible = false; }
    }

    private static readonly string[] HandNames = { "HandNone", "HandWater", "HandGrain", "HandFlour", "HandWool", "HandCloth" };
    private static string HandName(Good g) => (int)g >= 0 && (int)g < HandNames.Length ? HandNames[(int)g] : "HandGrain";

    private Good _handGood = Good.None;

    private void SetHand(Good g)
    {
        _handGood = g;
        foreach (var c in _hand!.GetChildren()) { _hand.RemoveChild(c); c.QueueFree(); }
        var m = ModelLib.Instance(TownVillagers.LoadModel(g == Good.None ? Good.Grain : g), HandName(g));
        m.Scale = Vector3.One * 1.4f;
        _hand.AddChild(m);
    }
}
