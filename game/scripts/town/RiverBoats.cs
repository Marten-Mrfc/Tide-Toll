using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// The boats on the river. n6 round 9: the drawn boat is the simulation's boat (TownRiverBoats*.cs decides everything:
/// the one line it sails on, its places, who moves when): each tick its place and its hull's heading
/// (<see cref="Town.BoatHullDir"/>, the bow up-river; a boat going out drops down astern) are read, the heading turned at
/// most <see cref="MaxTurn"/> a second toward it, and frames draw between the last two ticks (30, 60 and 120 frames a
/// second draw the same boat). Hulls are the simulation's: TownRulesRiver.BoatLength and BoatHalfBeam. On the water
/// (RiverBoats.Life.cs): bob and roll, the rowboat's oars, the barge's sweeps, a V wake that grows with speed, a loaded
/// boat lower in the water, a pennant on a full one leaving; at the quay the mooring line and the gangplank. The landing's
/// signs, yard and crane are <see cref="RiverLanding"/>; <see cref="CourseRiver"/> carries the
/// banks (the harbour pool included), the berths and the posts as the simulation has them.
/// </summary>
public partial class RiverBoats : Node3D
{
    public const float Cell = TownGround.Cell;
    public const int CargoSlots = 6;
    public const double SubStep = 0.05;
    /// <summary>Half a hull's beam and its length (cells): the simulation's (TownRulesRiver).</summary>
    public static double RowBeam => TownRulesRiver.BoatHalfBeam[0];
    public static double BargeBeam => TownRulesRiver.BoatHalfBeam[1];
    public static double RowLength => TownRulesRiver.BoatLength[0];
    public static double BargeLength => TownRulesRiver.BoatLength[1];
    /// <summary>The drawn bow turns at most this fast toward the simulation's hull (radians a second of game time).</summary>
    public const double MaxTurn = 100 * Math.PI / 180;

    private TownDriver _drv = null!;
    private Node3D _fleet = null!;
    public RiverLanding Landing { get; private set; } = null!;
    private RiverPlan? _plan;
    private CourseRiver? _river;
    private BoatFollower[] _f = Array.Empty<BoatFollower>();
    private Node3D[] _boat = Array.Empty<Node3D>(), _float = Array.Empty<Node3D>();
    private Node3D[] _row = Array.Empty<Node3D>(), _barge = Array.Empty<Node3D>();
    private MeshInstance3D[][] _cargo = Array.Empty<MeshInstance3D[]>();
    private int[] _sig = Array.Empty<int>(), _seenId = Array.Empty<int>();
    private BoatPhase[] _seenPhase = Array.Empty<BoatPhase>();
    private Good[] _cargoGood = Array.Empty<Good>();
    private bool[] _on = Array.Empty<bool>(), _barged = Array.Empty<bool>();

    /// <summary>For tests: where boat slot i is drawn (map cells), whether it is drawn, and its cargo pieces shown.</summary>
    public Vector2 Shown(int i) => i < _boat.Length ? new Vector2(_boat[i].Position.X / Cell, _boat[i].Position.Z / Cell) : default;
    public bool Drawn(int i) => i < _boat.Length && _boat[i].Visible;
    public int CargoShown(int i)
    {
        int n = 0;
        if (i < _cargo.Length) foreach (var c in _cargo[i]) if (c != null && c.Visible) n++;
        return n;
    }
    /// <summary>Night 6: the floating label is gone (the berth's sign says it, <see cref="RiverLanding.SignText"/>).</summary>
    public string LabelText(int i) => "";
    /// <summary>For tests: the drawn boat's bow (the simulation's heading convention) and the pose and phase read from the
    /// simulation (<see cref="BoatFollower"/>).</summary>
    public double ShownHeading(int i) => i < DrawnHeading.Length ? DrawnHeading[i] : 0;
    public BoatFollower? Follower(int i) => i < _f.Length ? _f[i] : null;
    public CourseRiver? Course => _river;
    public bool IsBarge(int i) => i < _barged.Length && _barged[i];
    public bool On(int i) => i < _on.Length && _on[i];

    public void Init(TownDriver drv)
    {
        _drv = drv;
        Name = "Boats";
        _fleet = new Node3D { Name = "Fleet" };
        AddChild(_fleet);
        Landing = new RiverLanding { Name = "Landing" };
        AddChild(Landing);
        Landing.Init(drv, this);
        drv.Stepped += OnTick;
    }

    /// <summary>The river as drawn for this town: the simulation's water edges per row (the harbour pool included), its
    /// berths and waiting places, and the crossings a waiting boat's post keeps clear of.</summary>
    private void MakeCourse(Town t, RiverPlan rp)
    {
        int n = t.Plan.Map.Size;
        // (round 9: the simulation's banks, the harbour pool included, its berths and post, its quay)
        var west = new double[n]; var east = new double[n];
        for (int y = 0; y < n; y++) { west[y] = rp.West[y]; east[y] = rp.East[y]; }
        var shape = new CourseShape();
        shape.ClearRows = new[] { rp.FordRow, rp.FerryRow, rp.FootRow, rp.DrawRow };
        shape.DrawRow = rp.DrawRow;
        shape.QuayFace = Town.QuayFace; shape.Clear = Town.QuayOff;
        _river = new CourseRiver(shape, west, east, rp.BerthY, rp.WaitY, rp.LandingRow);
        _plan = rp;
    }

    private void Build(int n)
    {
        foreach (var c in _fleet.GetChildren()) { _fleet.RemoveChild(c); c.QueueFree(); }
        _boat = new Node3D[n]; _float = new Node3D[n]; _row = new Node3D[n]; _barge = new Node3D[n];
        _cargo = new MeshInstance3D[n][]; _cargoReach = new float[n];
        _sig = new int[n]; _cargoGood = new Good[n]; _seenId = new int[n]; _seenPhase = new BoatPhase[n];
        _on = new bool[n]; _barged = new bool[n];
        _f = new BoatFollower[n];
        _px = new double[n]; _py = new double[n]; _ph = new double[n]; DrawnHeading = new double[n];
        BuildLife(n);
        BuildWake(n);
        for (int i = 0; i < n; i++)
        {
            var b = new Node3D { Name = "Boat" + i, Visible = false };
            _fleet.AddChild(b);
            _boat[i] = b;
            var fl = new Node3D { Name = "Float" };
            b.AddChild(fl);
            _float[i] = fl;
            _row[i] = Hull(ModelLib.Pick("rowboat", "ferry-raft"), (float)(RowLength * Cell), out var oars);
            _barge[i] = Hull(ModelLib.Pick("barge", "rowboat"), (float)(BargeLength * Cell), out _);
            fl.AddChild(_row[i]); fl.AddChild(_barge[i]);
            if (Crew(false) is { } bm) _row[i].AddChild(Unscaled(bm, _row[i]));
            if (Crew(true) is { } sk) _barge[i].AddChild(Unscaled(sk, _barge[i]));
            _cargo[i] = new MeshInstance3D[CargoSlots];
            AddLifeParts(i);
            AddWake(i);
            if (oars is { } o) { _oarL[i] = o.l; _oarR[i] = o.r; }
            _sig[i] = int.MinValue;
            _cargoGood[i] = Good.None;
            _seenId[i] = -1;
            _f[i] = new BoatFollower();
        }
    }

    public override void _Process(double delta)
    {
        var t = _drv.Town;
        if (!RiverReady(t)) return;
        int n = t.BoatCount;
        float a = _drv.Alpha;
        // Ticks the driver ran without telling (a test's RunBot, a load): the boats where the simulation has them now.
        // (n6 round 10: and the leaf where the simulation has it, not left at its angle from before the jump)
        if (t.Tick != _tickSeen) { for (int i = 0; i < n; i++) Track(t, i, true); KeepPose(n); LeafJump(t); _tickSeen = t.Tick; }
        for (int i = 0; i < n; i++) Draw(t, i, a, (float)delta);
        Landing.Frame(t, (float)delta);
        for (int i = 0; i < n; i++) Cargo(t, i);
    }

    /// <summary>The arrays sized for this town's boats (a new river or a new count rebuilds).</summary>
    private bool RiverReady(Town t)
    {
        var rp = t.RiverPlan;
        if (rp == null) { if (_boat.Length > 0) Build(0); _plan = null; _tickSeen = -1; return false; }
        if (!ReferenceEquals(rp, _plan) || _river == null) { MakeCourse(t, rp); Build(0); _tickSeen = -1; }
        if (t.BoatCount != _boat.Length) { Build(t.BoatCount); _tickSeen = -1; }
        return true;
    }

    private long _tickSeen = -1;
    private double[] _px = Array.Empty<double>(), _py = Array.Empty<double>(), _ph = Array.Empty<double>();
    /// <summary>For tests: called after the boats have followed each simulation tick (the same at every frame rate).</summary>
    public event Action? Ticked;

    /// <summary>Each simulation tick, in boat order: the boats read from the simulation; frames only draw between the last
    /// two ticks' places. So 30, 60 and 120 frames a second play the same river.</summary>
    private void OnTick()
    {
        var t = _drv.Town;
        if (!RiverReady(t)) return;
        int n = t.BoatCount;
        bool jump = _tickSeen < 0 || t.Tick - _tickSeen != 1;
        KeepPose(n);
        for (int i = 0; i < n; i++) Track(t, i, jump);
        if (jump) KeepPose(n);
        ShipTick(t);
        LeafTick(t);
        _tickSeen = t.Tick;
        Ticked?.Invoke();
    }

    private void KeepPose(int n)
    {
        if (_px.Length != n) { _px = new double[n]; _py = new double[n]; _ph = new double[n]; }
        for (int i = 0; i < n; i++) { _px[i] = _f[i].X; _py[i] = _f[i].Y; _ph[i] = _f[i].Heading; }
    }

    /// <summary>Boat slot i read from the simulation (each tick): its place, its hull's heading with the bow up-river
    /// (turned at most MaxTurn a second; at once on a jump or a new boat), its speed, its phase.</summary>
    private void Track(Town t, int i, bool jump)
    {
        var v = t.Boat(i);
        var f = _f[i];
        bool live = v.Phase != BoatPhase.Gone && v.Id >= 0;
        if (!live) { _on[i] = false; _seenId[i] = v.Id; return; }
        bool fresh = v.Id != _seenId[i];
        bool barge = v.Kind == BoatKind.Barge;
        t.BoatHullDir(i, out double ux, out double uy);
        double want = Math.Atan2(-uy, -ux), h = want;
        if (!fresh && !jump)
        {
            double d = CourseRiver.Wrap(want - f.Heading), m = MaxTurn * TownRules.Dt;
            h = f.Heading + Math.Clamp(d, -m, m);
        }
        double speed = Math.Sqrt((v.X - v.PrevX) * (v.X - v.PrevX) + (v.Y - v.PrevY) * (v.Y - v.PrevY)) / TownRules.Dt;
        int slot = v.Berth < 0 && v.Phase is BoatPhase.Arriving or BoatPhase.Waiting ? Math.Max(0, v.WaitSlot) : -1;
        f.Mirror(v.Id, barge ? BargeBeam : RowBeam, barge ? BargeLength : RowLength, v.Phase, v.Berth, slot, v.X, v.Y, h, speed);
        if (fresh)
        {
            _barged[i] = barge;
            _seenId[i] = v.Id;
            ResetLife(i);
            // (a boat first seen lying, a loaded town's, has its sweeps shipped already)
            _ship[i] = _shipShown[i] = ShipWanted(t, i, v) ? 1f : 0f;
            _px[i] = f.X; _py[i] = f.Y; _ph[i] = f.Heading;
        }
        _seenPhase[i] = v.Phase;
        _on[i] = true;
    }

    /// <summary>The frame: each boat drawn between its last two ticks' places, and everything on it eased.</summary>
    private void Draw(Town t, int i, float a, float delta)
    {
        var v = t.Boat(i);
        var f = _f[i];
        var b = _boat[i];
        bool live = v.Phase != BoatPhase.Gone && v.Id >= 0;
        b.Visible = _on[i];
        if (!_on[i]) return;
        bool isBarge = _barged[i];
        _row[i].Visible = !isBarge; _barge[i].Visible = isBarge;
        // (the simulation's own place between its last two ticks: the drawn boat is the simulation's)
        double x = v.PrevX + (v.X - v.PrevX) * a, y = v.PrevY + (v.Y - v.PrevY) * a;
        double h = _ph[i] + CourseRiver.Wrap(f.Heading - _ph[i]) * a;
        b.Position = new Vector3((float)x * Cell, 0, (float)y * Cell);
        b.Rotation = new Vector3(0, TownVillagers.HeadingYaw(h), 0);
        DrawnHeading[i] = h;
        Life(t, i, v, f, live, _drv.Paused ? 0 : delta * _drv.Speed, delta);
    }

    /// <summary>The cargo in boat i's hold (after the landing's frame, which knows what has landed).</summary>
    private void Cargo(Town t, int i)
    {
        var v = t.Boat(i);
        if (!_on[i] || v.Phase == BoatPhase.Gone || v.Id < 0) return;
        var f = _f[i];
        bool isBarge = _barged[i];
        // (n6 round 10: the hold shows what has landed in it: loads still on the quay or in the crane's net are left out)
        int landed = Math.Max(0, v.Loaded - (v.Phase == BoatPhase.Moored ? Landing.Unlanded(f.Berth) : 0));
        int sig = HashCode.Combine(v.Id, landed, v.Want, (int)v.Good);
        if (sig == _sig[i]) return;
        _sig[i] = sig;
        if (_cargoGood[i] != v.Good || _cargo[i][0] == null || _cargo[i][0].GetParent() != _float[i]) SetCargo(i, v.Good, isBarge);
        int show = v.Want <= 0 ? 0 : (int)Math.Ceiling(CargoSlots * Math.Min(1.0, landed / (double)v.Want));
        for (int k = 0; k < CargoSlots; k++) _cargo[i][k].Visible = k < show;
    }

    /// <summary>Per tick: sweeps and oars shipped or out (RiverBoats.Sweeps.cs, ShipWanted).</summary>
    private void ShipTick(Town t)
    {
        for (int i = 0; i < _f.Length; i++)
        {
            if (!_on[i]) continue;
            bool shipNow = ShipWanted(t, i, t.Boat(i));
            _ship[i] = Mathf.MoveToward(_ship[i], shipNow ? 1f : 0f, 1.1f * (float)TownRules.Dt);
        }
    }
}
