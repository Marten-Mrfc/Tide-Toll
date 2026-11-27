using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// The boats on the river. Round 4 drew them exactly on the simulation's numbers; night 6 (docs/plans/n6/
/// boats-build-sheet.md) draws each on a course of its own (<see cref="BoatFollower"/>): a smooth line, two lanes, the
/// S in to the quay, a push-off and a turning arc out, waiting boats at mooring posts below the quay, eased speed and a
/// bow that turns at a limited rate; never ahead of the simulation, which stays the truth for when and how far up-river
/// a boat is. The course is stepped in game seconds from the driver's interpolated clock (so 30, 60 and 120 frames a
/// second give the same boat), in steps of at most <see cref="SubStep"/>. On the water (RiverBoats.Life.cs): bob and
/// roll and a lean into bends, the rowboat's oars sweeping (shipped when it lies still) with a surge at each stroke, the
/// barge's two sweeps, a V wake that grows with speed, a loaded boat lower in the water, a pennant on a full one
/// leaving. At the quay (RiverBoats.Moor.cs): the mooring line and the gangplank. The hold fills as before, and the
/// landing's signs, yard and crane are <see cref="RiverLanding"/>.
/// </summary>
public partial class RiverBoats : Node3D
{
    public const float Cell = TownGround.Cell;
    public const int CargoSlots = 6;
    public const double SubStep = 0.05;
    /// <summary>Half a hull's beam and its length (cells), as drawn: the course keeps them clear of banks and boats.</summary>
    public const double RowBeam = 0.38, BargeBeam = 0.72, RowLength = 2.1, BargeLength = 4.25;

    private TownDriver _drv = null!;
    private Node3D _fleet = null!;
    public RiverLanding Landing { get; private set; } = null!;
    private RiverPlan? _plan;
    private CourseRiver? _river;
    private BoatFollower[] _f = Array.Empty<BoatFollower>();
    private Node3D[] _boat = Array.Empty<Node3D>(), _float = Array.Empty<Node3D>();
    private Node3D[] _row = Array.Empty<Node3D>(), _barge = Array.Empty<Node3D>();
    private MeshInstance3D[][] _cargo = Array.Empty<MeshInstance3D[]>();
    private MeshInstance3D[] _wake = Array.Empty<MeshInstance3D>();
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
    public bool Moving(int i) => i < _wake.Length && _wake[i].Visible;
    /// <summary>For tests: the drawn boat's bow (the simulation's heading convention), course distance behind the
    /// simulation, speed (cells a second), and its follower.</summary>
    public double ShownHeading(int i) => i < DrawnHeading.Length ? DrawnHeading[i] : 0;
    public double Behind(int i) => i < _f.Length ? _f[i].Lag : 0;
    public BoatFollower? Follower(int i) => i < _f.Length ? _f[i] : null;
    public CourseRiver? Course => _river;
    public bool IsBarge(int i) => i < _barged.Length && _barged[i];
    public bool On(int i) => i < _on.Length && _on[i];
    /// <summary>The drawbridge's leaf as drawn (RiverLayer sets it each frame; 1.2 fully up), and whether a drawn boat is
    /// at the bridge (so the drawn leaf stays up for it).</summary>
    public float BridgeShown = 1.2f;
    public bool AtBridge { get; private set; }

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

    /// <summary>The course for this town's river: the smoothed middle line, the water's edges per row, the berths and
    /// waiting places, and the crossings a waiting boat keeps clear of.</summary>
    private void MakeCourse(Town t, RiverPlan rp)
    {
        int n = t.Plan.Map.Size;
        var water = t.Plan.Map.Water;
        var west = new double[n]; var east = new double[n];
        for (int y = 0; y < n; y++)
        {
            int w = -1, e = -1;
            for (int x = 0; x < n; x++) if (water[y * n + x] != 0) { w = x; break; }
            for (int x = n - 1; x >= 0; x--) if (water[y * n + x] != 0) { e = x + 1; break; }
            west[y] = w < 0 ? rp.CourseX[y] - 2 : w; east[y] = e < 0 ? rp.CourseX[y] + 2 : e;
        }
        var shape = CourseShape.Game();
        shape.ClearRows = new[] { rp.FordRow, rp.FerryRow, rp.FootRow, rp.DrawRow };
        shape.DrawRow = rp.DrawRow;
        _river = new CourseRiver(shape, rp.CourseX, west, east, rp.BerthY, rp.WaitY, rp.LandingRow);
        _plan = rp;
    }

    private void Build(int n)
    {
        foreach (var c in _fleet.GetChildren()) { _fleet.RemoveChild(c); c.QueueFree(); }
        _boat = new Node3D[n]; _float = new Node3D[n]; _row = new Node3D[n]; _barge = new Node3D[n];
        _cargo = new MeshInstance3D[n][]; _wake = new MeshInstance3D[n];
        _sig = new int[n]; _cargoGood = new Good[n]; _seenId = new int[n]; _seenPhase = new BoatPhase[n];
        _on = new bool[n]; _barged = new bool[n];
        _f = new BoatFollower[n];
        _px = new double[n]; _py = new double[n]; _ph = new double[n]; DrawnHeading = new double[n];
        BuildLife(n);
        for (int i = 0; i < n; i++)
        {
            var b = new Node3D { Name = "Boat" + i, Visible = false };
            _fleet.AddChild(b);
            _boat[i] = b;
            var fl = new Node3D { Name = "Float" };
            b.AddChild(fl);
            _float[i] = fl;
            _row[i] = Hull(ModelLib.Pick("rowboat", "ferry-raft"), 4.2f, out var oars);
            _barge[i] = Hull(ModelLib.Pick("barge", "rowboat"), 8.5f, out _);
            fl.AddChild(_row[i]); fl.AddChild(_barge[i]);
            if (Crew(false) is { } bm) _row[i].AddChild(Unscaled(bm, _row[i]));
            if (Crew(true) is { } sk) _barge[i].AddChild(Unscaled(sk, _barge[i]));
            _cargo[i] = new MeshInstance3D[CargoSlots];
            _wake[i] = new MeshInstance3D { Name = "Wake", Mesh = WakeMesh(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
            b.AddChild(_wake[i]);
            AddLifeParts(i);
            if (oars is { } o) { _oarL[i] = o.l; _oarR[i] = o.r; }
            _sig[i] = int.MinValue;
            _cargoGood[i] = Good.None;
            _seenId[i] = -1;
            _f[i] = new BoatFollower(_river!);
        }
    }

    public override void _Process(double delta)
    {
        var t = _drv.Town;
        if (!RiverReady(t)) return;
        int n = t.BoatCount;
        float a = _drv.Alpha;
        // Ticks the driver ran without telling (a test's RunBot, a load): follow them now, on the same fixed steps,
        // with the simulation's places as they are now (or jump there when it is too far).
        if (t.Tick != _tickSeen)
        {
            long missed = t.Tick - _tickSeen;
            bool jump = _tickSeen < 0 || missed < 0 || missed * TownRules.Dt > MaxFollow;
            for (int i = 0; i < n; i++) Track(t, i, jump);
            if (jump) { for (int i = 0; i < n; i++) if (_on[i] && t.Boat(i).Id >= 0 && t.Boat(i).Phase != BoatPhase.Gone) _f[i].Resync(t.Boat(i).Y); }
            else for (long k = 0; k < missed * StepsPerTick; k++) SubStepAll(t, 1.0);
            KeepPose(n);
            _tickSeen = t.Tick;
        }
        for (int i = 0; i < n; i++) Draw(t, i, a, (float)delta);
        Landing.Frame(t, (float)delta);
    }

    /// <summary>The course is built and the arrays sized for this town's boats (a new river or a new count rebuilds).</summary>
    private bool RiverReady(Town t)
    {
        var rp = t.RiverPlan;
        if (rp == null) { if (_boat.Length > 0) Build(0); _plan = null; _tickSeen = -1; return false; }
        if (!ReferenceEquals(rp, _plan) || _river == null) { MakeCourse(t, rp); Build(0); _tickSeen = -1; }
        if (t.BoatCount != _boat.Length) { Build(t.BoatCount); _tickSeen = -1; }
        return true;
    }

    /// <summary>The longest stretch of game time the drawn boats follow step by step; a longer jump (a test running the
    /// town ahead, a load) puts them where their course says at once.</summary>
    public const double MaxFollow = 20.0;
    /// <summary>Fixed steps of the course per simulation tick (SubStep each).</summary>
    public const int StepsPerTick = 2;
    private long _tickSeen = -1;
    private double[] _px = Array.Empty<double>(), _py = Array.Empty<double>(), _ph = Array.Empty<double>();
    /// <summary>For tests: called after the boats have followed each simulation tick (the same at every frame rate).</summary>
    public event Action? Ticked;

    /// <summary>Night 6, round 3: every decision and every move of the drawn boats happens here, once per simulation
    /// tick, on fixed steps of game time in a fixed order over the boats; frames only interpolate between the last two
    /// ticks' places (as the simulation's own places are drawn). So 30, 60 and 120 frames a second play the same river.</summary>
    private void OnTick()
    {
        var t = _drv.Town;
        if (!RiverReady(t)) return;
        int n = t.BoatCount;
        if (_tickSeen >= 0 && t.Tick - _tickSeen != 1) { _tickSeen = t.Tick - 1; }
        KeepPose(n);
        for (int i = 0; i < n; i++) Track(t, i, _tickSeen < 0);
        if (_tickSeen < 0) { for (int i = 0; i < n; i++) if (_on[i] && t.Boat(i).Phase != BoatPhase.Gone) _f[i].Resync(t.Boat(i).Y); KeepPose(n); }
        else for (int k = 1; k <= StepsPerTick; k++) SubStepAll(t, k / (double)StepsPerTick);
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

    /// <summary>One fixed step for every boat in order: give way, then follow toward the simulation's place u of the
    /// way through the tick.</summary>
    private void SubStepAll(Town t, double u)
    {
        int n = t.BoatCount;
        GiveWay(t);
        for (int i = 0; i < n; i++)
        {
            var f = _f[i];
            if (!_on[i] || f.P.Count == 0) continue;
            var v = t.Boat(i);
            bool live = v.Phase != BoatPhase.Gone && v.Id >= 0 && v.Id == f.Id;
            double simY = v.PrevY + (v.Y - v.PrevY) * u;
            if (live) f.Step(SubStep, simY, false);
            else if (!f.Done) f.Step(SubStep, simY, true);
            if (f.Done) _on[i] = false;
        }
    }

    /// <summary>New boats and the simulation's phase changes (each tick, in boat order).</summary>
    private void Track(Town t, int i, bool jump)
    {
        var v = t.Boat(i);
        var f = _f[i];
        bool live = v.Phase != BoatPhase.Gone && v.Id >= 0;
        double simY = v.Y;
        if (live && v.Id != _seenId[i])
        {
            bool barge = v.Kind == BoatKind.Barge;
            _barged[i] = barge;
            int slot = v.Berth < 0 && v.Phase is BoatPhase.Arriving or BoatPhase.Waiting ? GuessSlot(t, i, v) : -1;
            f.Begin(v.Id, barge ? BargeBeam : RowBeam, barge ? BargeLength : RowLength, v.Phase, v.Berth, slot, simY);
            // A boat first seen mid-visit (a loaded town) or long after it came: where its course has it, at once.
            if (simY < t.Plan.Map.Size - 0.5 || jump) f.Resync(simY);
            _seenId[i] = v.Id; _seenPhase[i] = v.Phase;
            ResetLife(i);
            _on[i] = true;
            _px[i] = f.X; _py[i] = f.Y; _ph[i] = f.Heading;
        }
        else if (live && v.Phase != _seenPhase[i])
        {
            if (v.Phase == BoatPhase.Waiting && f.Slot != NearestWait(v.Y))
            {
                // The waiting place was guessed wrong: the course in to the right post (seldom; a short move).
                f.Begin(v.Id, f.Beam, f.Length, BoatPhase.Waiting, -1, NearestWait(v.Y), simY);
                f.Resync(simY);
            }
            else f.Enter(v.Phase, v.Berth);
            _seenPhase[i] = v.Phase;
        }
        if (!live && (!_on[i] || f.Done || f.P.Count == 0 || jump)) { _on[i] = false; _seenId[i] = v.Id; }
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
        double x = _px[i] + (f.X - _px[i]) * a, y = _py[i] + (f.Y - _py[i]) * a;
        double h = _ph[i] + BoatPath.Wrap(f.Heading - _ph[i]) * a;
        b.Position = new Vector3((float)x * Cell, 0, (float)y * Cell);
        b.Rotation = new Vector3(0, TownVillagers.HeadingYaw(h), 0);
        DrawnHeading[i] = h;
        Life(t, i, v, f, live, _drv.Paused ? 0 : delta * _drv.Speed, delta);
        if (!live) return;
        int sig = HashCode.Combine(v.Id, v.Loaded, v.Want, (int)v.Good);
        if (sig == _sig[i]) return;
        _sig[i] = sig;
        if (_cargoGood[i] != v.Good || _cargo[i][0] == null || _cargo[i][0].GetParent() != _float[i]) SetCargo(i, v.Good, isBarge);
        int show = v.Want <= 0 ? 0 : (int)Math.Ceiling(CargoSlots * Math.Min(1.0, v.Loaded / (double)v.Want));
        for (int k = 0; k < CargoSlots; k++) _cargo[i][k].Visible = k < show;
    }

    /// <summary>Per tick: a barge ships its sweeps where boats lie or when another boat is near abreast; oars are
    /// shipped while a boat lies still.</summary>
    private void ShipTick(Town t)
    {
        for (int i = 0; i < _f.Length; i++)
        {
            if (!_on[i]) continue;
            var f = _f[i]; var v = t.Boat(i);
            bool live = v.Phase != BoatPhase.Gone && v.Id == f.Id;
            bool lying = live && f.Lag < 0.08 && f.Speed < 0.2 && v.Phase is BoatPhase.Moored or BoatPhase.Waiting;
            bool shipNow = lying || (_barged[i] && (f.Y > _river!.ReachTop - 2 && f.Y < _river.ReachBottom + 4 || NearAbreast(i)));
            _ship[i] = Mathf.MoveToward(_ship[i], shipNow ? 1f : 0f, 1.1f * (float)TownRules.Dt);
        }
    }

    private float _leaf, _leafPrev;
    /// <summary>Per tick: the drawbridge's leaf as drawn: never lower than the simulation's, and up (or going up) while a
    /// drawn boat is at the bridge.</summary>
    private void LeafTick(Town t)
    {
        _leafPrev = _leaf;
        float sim = (float)t.DrawbridgeAngle;
        float rate = (float)(TownRules.Dt * 1.2 / Math.Max(0.5, t.LiftSeconds));
        // Nobody is drawn on a raised leaf: with a villager on the bridge (the simulation lets walkers on once its own
        // leaf is down) it is held up only for a drawn boat already under it; boats coming hold short of it meanwhile.
        // A villager coming to the bridge (within three cells of its ends) brings the leaf down in good time (0.8 s), and
        // boats hold short of it meanwhile.
        bool walker = WalkerOnBridge(t, 3.0);
        bool keepUp = AtBridge && (!walker || BoatUnderLeaf);
        float down = walker ? (float)(TownRules.Dt * 1.2 / 0.8) : rate;
        _leaf = Math.Max(sim, keepUp ? Mathf.MoveToward(_leaf, 1.2f, rate) : Mathf.MoveToward(_leaf, sim, down));
        BridgeShown = _leaf;
    }

    /// <summary>For tests: whether a villager stands on the drawbridge's span (map cells), and whether a drawn boat is
    /// under the leaf now.</summary>
    public bool WalkerOnBridge(Town t, double margin = 0)
    {
        int dr = _river?.Shape.DrawRow ?? -1;
        if (dr < 0 || !t.CrossingExists(RiverLinkKind.Drawbridge)) return false;
        double w = _river!.WestAt(dr + 0.5) - 0.3 - margin, e = _river.EastAt(dr + 0.5) + 0.3 + margin;
        for (int i = 0; i < t.VillagerCount; i++)
        {
            var v = t.Villager(i);
            if (v.Y > dr - 0.2 - margin * 0.5 && v.Y < dr + 1.2 + margin * 0.5 && v.X > w && v.X < e) return true;
        }
        return false;
    }
    public bool BoatUnderLeaf { get; private set; }

    /// <summary>The leaf as drawn this frame (between the last two ticks), never lower than the simulation's angle.</summary>
    public float LeafShown(float a, float sim) => Math.Max(sim, _leafPrev + (_leaf - _leafPrev) * a);

    /// <summary>For tests: the drawn (interpolated) bow of boat i.</summary>
    public double[] DrawnHeading = Array.Empty<double>();

    /// <summary>Boats give way (drawing only): one coming in holds back while a boat ahead of it is pushing off or
    /// turning (until it has turned and gone into the far lane), and a moored boat waits to push off while one coming in
    /// is close below it. Each holds where it is (braking), behind the simulation as the course allows.</summary>
    private void GiveWay(Town t)
    {
        int n = _f.Length;
        if (_held.Length != n) _held = new bool[n];
        for (int i = 0; i < n; i++) { _f[i].Cap = double.MaxValue; _f[i].HardCap = double.MaxValue; }
        if (_river == null) return;
        // The drawbridge: a drawn boat near it keeps (or puts) the drawn leaf up; one coming to it while the leaf is not
        // fully up holds short of it (bow 0.15 cells off the leaf's row) until it is.
        int dr = _river!.Shape.DrawRow;
        bool at = false, underAny = false;
        for (int i = 0; i < n && dr >= 0; i++)
        {
            var fi = _f[i];
            if (!_on[i] || fi.P.Count == 0 || fi.Done) continue;
            double half = fi.Length / 2, stop = fi.Speed * fi.Speed / 8.0 + 0.5;
            bool up = fi.OutAt < 0;
            double front = up ? fi.Y - half : fi.Y + half;                       // the end that leads (astern: the stern)
            double toLeaf = up ? front - (dr + 1.15) : (dr - 0.15) - front;     // distance to stop short of the leaf
            bool under = fi.Y + half > dr - 0.2 && fi.Y - half < dr + 1.2;
            if (under || (toLeaf > -0.2 && toLeaf < 4.0 + stop)) at = true;
            // (a boat too close to stop short of the leaf counts as under it: the leaf stays up for it)
            if (under || (toLeaf >= -0.2 && toLeaf < fi.Speed * fi.Speed / 8.0 + 0.3)) underAny = true;
            if (!under && toLeaf >= 0 && toLeaf < 3.0 + stop && BridgeShown < 1.15f) fi.HardCap = Math.Min(fi.HardCap, fi.SAlong + toLeaf);
        }
        AtBridge = at;
        BoatUnderLeaf = underAny;
        for (int i = 0; i < n; i++)
        {
            var fi = _f[i];
            bool held = false;
            if (!_on[i] || fi.P.Count == 0 || fi.Done) { _held[i] = false; continue; }
            for (int j = 0; j < n; j++)
            {
                if (j == i || !_on[j]) continue;
                var fj = _f[j];
                if (fj.P.Count == 0 || fj.Done) continue;
                double gap = (fi.Length + fj.Length) / 2 + 1.2;
                bool jIn = fj.OutAt < 0 && !fj.Yielding && (fj.Speed > 0.05 || fj.Lag > 0.05);
                // A: i is coming in, j is ahead of it (north) and on its way out (pushing off or turning), or is leaving
                // the berth i is going to and has not yet passed it: i holds.
                if (fi.OutAt < 0 && fj.OutAt >= 0 && fj.Y < fi.Y + 0.5 && fj.OutProgress > 0 && fj.OutProgress < 1 && fi.Y - fj.Y < gap + 3.0)
                    fi.Cap = fi.SAlong;
                // A2: j is leaving the berth i is going to and has not passed it: i stays where it is (a waiting boat at
                // its post) until j has gone by, however long.
                if (fi.OutAt < 0 && fj.OutAt >= 0 && fj.Berth == fi.Berth && fi.Berth >= 0 && fj.Y < fi.Y + 0.5 && fi.Y - fj.Y < gap + 12.0 &&
                    (fi.Speed < 0.05 || fi.HardCap < double.MaxValue || _held[i]))
                { fi.HardCap = Math.Min(fi.HardCap, fi.SAlong); held = true; }
                double stop = (fi.Speed * fi.Speed + fj.Speed * fj.Speed) / (2 * 4.0) + 0.5;
                // H: whatever the way, a boat keeps a length off a boat ahead of it in its own path (by its actual bow and
                // the way it moves: a barge going out moves astern). Head-on, the one coming in holds (the one going out has
                // the way); two of a kind, the later in the list holds.
                if (Ahead(fi, fj, stop) && (!Ahead(fj, fi, stop) || Yields(i, j)))
                    fi.HardCap = Math.Min(fi.HardCap, fi.SAlong);
                // G: i is coming in (or slipping its post) and j is going out toward it or alongside it in water too narrow
                // for both (closer across than both beams and 0.6): i holds until j has gone by.
                if (fi.OutAt < 0 && fj.OutAt >= 0 && fj.OutProgress > 0 && fj.Y < fi.Y + 0.5 * (fi.Length + fj.Length) && fi.Y - fj.Y < gap + stop + 2.0 &&
                    Math.Abs(fi.X - fj.X) < fi.Beam + fj.Beam + 0.6)
                    fi.HardCap = Math.Min(fi.HardCap, fi.SAlong);
                // J: i is going out and j is turning (or pushing off) near it: i holds until j's turn is done (a turning
                // boat lies across the river); two turning at once, the later in the list holds.
                if (fi.OutAt >= 0 && fj.OutAt >= 0 && fj.OutProgress > 0 && fj.OutProgress < 1 && Math.Abs(fi.Y - fj.Y) < gap + stop &&
                    (fi.OutProgress >= 1 || fi.OutProgress <= 0 || i > j))
                    fi.HardCap = Math.Min(fi.HardCap, fi.SAlong);
                // I: the reach where boats lie is one lane wide for boats meeting (the lane up moves out past the lying
                // boats): a boat coming up waits below it while a boat going out is still in it or above it.
                double gate = _river!.ReachBottom + 3.0;
                if (fi.OutAt < 0 && !fi.Done && fi.Y > gate && fi.Y - fi.Length / 2 - gate < 1.0 + stop && fj.OutAt >= 0 && fj.Y < gate + fj.Length / 2 + 1.0)
                    fi.HardCap = Math.Min(fi.HardCap, fi.SAlong);
                // F: two barges cannot pass each other in a bend of an 8 m river: one coming up holds while a barge going
                // down is ahead of it and close (until it has gone by), where the course is straight enough to pass.
                if (fi.OutAt < 0 && fj.OutAt >= 0 && fi.Beam > 0.5 && fj.Beam > 0.5 && fj.Y < fi.Y && fi.Y - fj.Y < fi.Length + 6.0 + stop)
                    fi.HardCap = Math.Min(fi.HardCap, fi.SAlong);
                // B: i lies at the quay or a post and is to leave; j is coming in through the reach where boats lie (the
                // river is too narrow for a barge to pass another there) and is not itself holding: i waits to push off.
                // (hard: it waits however long; a boat coming in goes on to its post or berth, out of the lane)
                bool jMoving = fj.OutAt < 0 && (fj.Speed > 0.05 || fj.Lag > 0.05);
                if (fi.OutAt >= 0 && fi.OutProgress <= 0 && jMoving && fj.Berth != fi.Berth && fj.Y > _river!.ReachTop && fj.Y < _river.ReachBottom + 4.0)
                    fi.HardCap = Math.Min(fi.HardCap, fi.SAlong);
                // C: i is on its way out (still above j) and j is coming up close below it: i waits.
                // (only in the reach where the up lane moves out to pass the lying boats; elsewhere the lanes are apart)
                if (fi.OutAt >= 0 && fi.OutProgress > 0 && jIn && fj.Y > fi.Y && fj.Y - fi.Y < gap + 3.0 && fj.Y < _river!.ReachBottom + 4.0)
                    fi.Cap = fi.SAlong;
            }
            _held[i] = held;
        }
    }

    private bool[] _held = Array.Empty<bool>();

    /// <summary>Whether boat j lies ahead of boat i in i's path: ahead along the way i moves (its bow, or its stern going
    /// astern), within both half-lengths, 0.8 cells and the stopping distance, and closer across than both beams and 0.3.</summary>
    private static bool Ahead(BoatFollower fi, BoatFollower fj, double stop)
    {
        double ux = Math.Cos(fi.Heading), uy = Math.Sin(fi.Heading);
        if (fi.Astern && fi.OutAt >= 0) { ux = -ux; uy = -uy; }
        double dx = fj.X - fi.X, dy = fj.Y - fi.Y;
        double along = dx * ux + dy * uy, across = Math.Abs(-dx * uy + dy * ux);
        return along > 0 && along < (fi.Length + fj.Length) / 2 + 0.8 + stop && across < fi.Beam + fj.Beam + 0.3;
    }

    /// <summary>Head-on: which of two boats holds (i yields to j): the one coming in, else the later in the list.</summary>
    private bool Yields(int i, int j)
    {
        bool iOut = _f[i].OutAt >= 0, jOut = _f[j].OutAt >= 0;
        if (iOut != jOut) return !iOut;
        return i > j;
    }

    /// <summary>The waiting place nearest where the simulation lies waiting.</summary>
    private int NearestWait(double y)
    {
        var w = _river!.SimWaitY;
        int best = 0;
        for (int k = 1; k < w.Length; k++) if (Math.Abs(w[k] - y) < Math.Abs(w[best] - y)) best = k;
        return best;
    }

    /// <summary>The waiting place a boat coming up without a berth is going to: the simulation gives each new one the
    /// lowest place no other boat is going to or lying at (TownRiver.SpawnBoat); the view does not say, so it is
    /// worked out the same way from the places the drawn boats hold. Checked when it starts to wait.</summary>
    private int GuessSlot(Town t, int i, BoatView v)
    {
        if (v.Phase == BoatPhase.Waiting) return NearestWait(v.Y);
        for (int k = 0; k < _river!.SimWaitY.Length; k++)
        {
            bool used = false;
            for (int j = 0; j < _f.Length; j++)
            {
                if (j == i || _seenId[j] < 0) continue;
                var o = t.Boat(j);
                if (o.Id == _seenId[j] && o.Berth < 0 && o.Phase is BoatPhase.Arriving or BoatPhase.Waiting && _f[j].Slot == k) used = true;
            }
            if (!used) return k;
        }
        return 0;
    }
}
