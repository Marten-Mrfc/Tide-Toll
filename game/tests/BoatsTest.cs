using System;
using System.Threading.Tasks;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game.Tests;

/// <summary>
/// game-boats (night 6, boats-build-sheet.md "How it is judged" 2; tools/boats-check.sh runs it at fixed 60, 30 and
/// 120 frames a second): a real second age (seed 1, the payback bot to the charter, rung in, the bot playing on until
/// the crane stands and boats lie at both berths), then nobody buys and the town runs at 1x and at 4x, sampled every
/// frame:
/// <list type="bullet">
/// <item>no drawn boat moves or turns more than the course allows between two frames (3.6 cells and 100 degrees a
/// game second: the prototype's third of a cell and ten degrees a tick);</item>
/// <item>every drawn boat within 0.01 cells of the simulation's place between its last two ticks; the drawn leaf
/// never lower than the simulation's angle, nor higher by more than a tick's lowering;</item>
/// <item>no two hulls overlap; no hull touches a bank or the quay's face, nor the drawbridge's row while it is down;</item>
/// <item>the crane's lifts (or the loads carried by hand) add up to the loads taken aboard, no lift is empty, and the
/// treadwheel stands still when nothing is being loaded; line and gangplank never change in one frame;</item>
/// <item>the boats' node (with the landing) allocates nothing per frame; a whole frame stays inside game-perf's 1x gate.</item>
/// </list>
/// </summary>
public partial class BoatsTest : TownTestBase
{
    protected override string Marker => "BOATS PASS";
    private int _fps = 60, _seed = 1;
    private double _bend = 1;

    /// <summary>The worst ratio, over both kinds' lines below the landing stretch, of the line's length per row on its
    /// segment (sampled every hundredth of a row) to its length per row on the one-row chord TopSpeed reads.</summary>
    private static double LineBend(RiverPlan rp)
    {
        double worst = 1; int n = rp.West.Length;
        for (int k = 0; k < 2; k++)
            for (double y = rp.StretchEnd; y < n - 1; y += 0.01)
            {
                double seg = (Town.LineAt(rp, k, y + 0.01) - Town.LineAt(rp, k, y)) / 0.01;
                double chord = Town.LineAt(rp, k, y + 0.5) - Town.LineAt(rp, k, y - 0.5);
                worst = Math.Max(worst, Math.Sqrt(1 + seg * seg) / Math.Sqrt(1 + chord * chord));
            }
        return worst;
    }
    private long _frames, _samples, _overlaps, _bank, _bridge, _far, _leafUp, _wheelMoved;
    private double _worstStep, _worstTurn, _worstAcross, _worstRate;
    private double _clock = double.NaN;
    private Vector2[] _last = Array.Empty<Vector2>();
    private double[] _lastH = Array.Empty<double>();
    private int[] _lastId = Array.Empty<int>();
    private float[] _lastLine = Array.Empty<float>(), _lastPlank = Array.Empty<float>();
    private double _worstYield;
    private float _lastWheel;
    private readonly System.Collections.Generic.List<string> _trace = new();
    private long _walkerOnLeaf;
    private long _holds, _twoBarges, _waitWhileMoored, _heldBehind;
    private readonly Vector2[] _ha = new Vector2[6], _hb = new Vector2[6], _hc = new Vector2[6];
    private string _firstFault = "";
    private readonly System.Collections.Generic.List<string> _soft = new();
    private readonly System.Collections.Generic.Dictionary<string, string> _first = new();
    private readonly System.Collections.Generic.Dictionary<string, int> _kinds = new();
    private System.Collections.Generic.IEnumerable<string> _firsts => System.Linq.Enumerable.Select(_first, kv => kv.Key + ": " + kv.Value);

    private void Soft(bool ok, string what) { if (!ok) _soft.Add(what); }

    private partial class AllocProbe : Node
    {
        public long Mark, Sum, Frames;
        public AllocProbe? Begin;
        public override void _Process(double delta)
        {
            long now = GC.GetAllocatedBytesForCurrentThread();
            if (Begin == null) Mark = now;
            else { Sum += now - Begin.Mark; Frames++; }
        }
    }

    protected override async Task Run()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--fps=")) _fps = int.Parse(a.Substring(6));
            if (a.StartsWith("--seed=")) _seed = int.Parse(a.Substring(7));
        }
        var town = new Town(_seed);
        var bot = new TownBot(BotKind.Payback, _seed);
        var ev = new System.Collections.Generic.List<TownEvent>();
        int ticks = 0;
        while (!town.CanRingNextAge && ticks < 20 * 60 * 60 * 10) { town.Step(); bot.Act(town); ticks++; if (ticks % 600 == 0) town.DrainEvents(ev); }
        town.DrainEvents(ev);
        Check(town.CanRingNextAge, "the bot reached the charter");
        Main.Driver.Adopt(town);
        // Paused while the pages turn: the same town at every frame rate (frames do not step the simulation here).
        Main.Driver.SetPaused(true);
        await Frames(10);
        T.RingNextAge();
        for (int i = 0; i < 600 && !Main.River.Built; i++) await Frames(1);
        for (int i = 0; i < 5; i++)
        {
            if (Main.Hud.AgePageOpen) Main.Hud.CloseAgePage(quiet: true);
            if (Main.Menu.IsPaused) Main.Menu.Resume();
            Main.Driver.SetPaused(true);
            await Frames(20);
        }
        bot.PlayOn = true;
        Main.Driver.SetPaused(true);
        static int Moored(Town t) { int n = 0; for (int i = 0; i < t.BoatCount; i++) if (t.Boat(i).Phase == BoatPhase.Moored) n++; return n; }
        Main.Driver.RunBot(bot, t => t.CraneFactor > 1.0001 && t.CrossingExists(RiverLinkKind.Drawbridge) && Moored(t) >= 2, 90 * 60 * TownRules.TickHz);
        Check(T.CraneFactor > 1.0001, "the crane stands");
        Main.Driver.SetSpeed(1);
        Main.Driver.SetPaused(false);
        await Frames(30);
        var boats = Main.Boats;
        // The trace: every boat's place each second of game time, compared across 30, 60 and 120 fps by boats-check.sh.
        boats.Ticked += () =>
        {
            if (T.Tick % 10 != 0) return;
            for (int i = 0; i < T.BoatCount; i++)
            {
                var f = boats.Follower(i);
                if (f == null || !boats.Drawn(i) && !boats.On(i)) continue;
                _trace.Add($"{T.Tick} {f.Id} {f.X:0.0000} {f.Y:0.0000} {f.Heading:0.0000}");
            }
        };
        var parent = boats.GetParent();
        var begin = new AllocProbe { Name = "BoatsAllocBegin" };
        var end = new AllocProbe { Name = "BoatsAllocEnd", Begin = begin };
        parent.AddChild(begin); parent.MoveChild(begin, boats.GetIndex());
        parent.AddChild(end); parent.MoveChild(end, boats.GetIndex() + 1);
        await Frames(10);
        var land = boats.Landing;
        long seen0 = land.UnitsSeen, done0 = land.UnitsDone, unseen0 = land.UnitsUnseen;
        int pend0 = land.UnitsPending + land.UnitsInFlight, lifts0 = land.Lifts;
        begin.Sum = end.Sum = 0; end.Frames = 0;
        long g0 = GC.GetAllocatedBytesForCurrentThread(); long f0 = _frames;
        // n6 round 9 (was "a step at most OpenRiverSpeed + 0.25 cells a second and 0.02": wrong on seed 3, 0.294 cells in
        // 0.067 s): the simulation sets a boat's speed from the line's slope over one row's chord (TownRiverBoats.TopSpeed),
        // so on a segment of the line that bends inside that row it runs faster along the line by the segment's length
        // over the chord's. The bound takes the worst such ratio of this map's line on the open river (LineBend), and the
        // ratio must stay under 1.2: a line that bends harder fails.
        _bend = LineBend(T.RiverPlan!);
        Soft(_bend < 1.2, $"the line bends no harder than 1.2 of its row's chord ({_bend:0.000})");
        Notes.Add($"bend={_bend:0.000}");
        if (boats.Course is { } cr)
            GD.Print($"BOATS GEOMETRY river: rows {cr.N}, landing row {cr.LandingRow}, drawbridge row {cr.Shape.DrawRow}, berths {cr.BerthY[0]:0.00}/{cr.BerthY[1]:0.00}, posts {cr.PostY(0, 2.1):0.00}/{cr.PostY(1, 2.1):0.00}/{cr.PostY(2, 2.1):0.00} (barge {cr.PostY(0, 4.25):0.00}/{cr.PostY(1, 4.25):0.00}/{cr.PostY(2, 4.25):0.00}), sim's landing stretch {T.StretchTop:0.00}..{T.StretchBottom:0.00}, barge {TownRulesRiver.BoatLength[1]} x {2 * TownRulesRiver.BoatHalfBeam[1]}");
        await Watch(150);
        long perFrame = (GC.GetAllocatedBytesForCurrentThread() - g0) / Math.Max(1, _frames - f0);
        long boatBytes = end.Sum / Math.Max(1, end.Frames);
        Main.Driver.SetSpeed(4);
        await Watch(600);
        // More of the river, so the watch meets two boats held at the drawbridge at once (the same length at every rate).
        await Watch(900);
        // n6 round 9: boats now take the river in turn, so two barges are on it together less often; the watch goes on
        // (the same length at every rate: it depends only on the simulation) until it has met them, at most 2700 s more.
        for (int k = 0; k < 3 && _twoBarges == 0; k++) await Watch(900);
        Main.Driver.SetSpeed(1);
        // Let the last lift land, then count.
        Main.Driver.SetPaused(true);
        for (int f = 0; f < _fps * 5 && land.UnitsInFlight > 0; f++) await Frames(1);
        // The sign's tooltip: the words for the boat at a berth (good, how much of how much, time left, request).
        string tipWant = "";
        for (int k = 0; k < 2 && tipWant.Length == 0; k++)
        {
            land.TipForced = k;
            await Frames(2);
            for (int i = 0; i < T.BoatCount; i++)
            {
                var v = T.Boat(i);
                if (v.Berth == k && v.Phase is BoatPhase.Arriving or BoatPhase.Moored)
                {
                    tipWant = $"{v.Good}: {v.Loaded} of {v.Want}";
                    Soft(land.TipText.StartsWith(tipWant) && land.TipText.Contains("Time: ") && (!v.Request || land.TipText.Contains(v.Skipper)),
                        $"the sign's tooltip says the boat's wants ({land.TipText.Replace('\n', '/')} for {tipWant})");
                }
            }
        }
        land.TipForced = -1;
        await Frames(2);
        Soft(tipWant.Length > 0, "a boat at a berth for the tooltip check");
        Soft(land.TipText.Length == 0, "the tooltip hides when the pointer leaves");
        long seen = land.UnitsSeen - seen0, done = land.UnitsDone - done0 + (land.UnitsUnseen - unseen0);
        int pend = land.UnitsPending + land.UnitsInFlight;
        Soft(seen > 0, "loads went aboard while watched");
        Soft(_walkerOnLeaf == 0, $"no villager drawn on a leaf raised above the simulation's ({_walkerOnLeaf} frames)");
        // Round 6 (was "a boat held below the drawbridge with another behind it": a scene of the old design, where the
        // drawing queued boats at the leaf; under the simulation's rule only one boat can be at the bridge and the other
        // waits at its post or the gate, which sim.tests' TownBoatTrafficTests proves at every tick): a boat held below the leaf.
        // (n6 round 9: the three scenes below are seed 1's; the pool map and the stack map, boats-check.sh, keep every
        // other check)
        Soft(_seed != 1 || _holds > 0, $"the watch met a boat held below the drawbridge's leaf ({_holds} frames; with another standing below {_heldBehind}; bridge built {T.CrossingExists(RiverLinkKind.Drawbridge)})");
        Soft(_seed != 1 || _waitWhileMoored > 0, $"the watch met a boat waiting for a berth while another lay moored ({_waitWhileMoored} frames)");
        Soft(_seed != 1 || _twoBarges > 0, $"the watch met two barges on the river at once ({_twoBarges} frames)");
        Soft(done + pend == seen + pend0, $"the crane's lifts add up to the loads taken aboard ({done} lifted, {pend} waiting, {seen} seen, {pend0} waiting at the start)");
        Soft(land.EmptyLifts == 0, $"no lift is empty ({land.EmptyLifts})");
        Soft(land.Lifts - lifts0 > 0, "the crane lifted");
        Soft(_wheelMoved == 0, $"the treadwheel stands still with nothing to load ({_wheelMoved} frames)");
        Soft(_overlaps == 0, $"no two hulls overlap ({_overlaps} frames)");
        Soft(_bank == 0, $"no hull touches a bank or the quay ({_bank} frames)");
        Soft(_bridge == 0, $"no hull on the drawbridge while it is down ({_bridge} frames)");
        Soft(_leafUp == 0, $"the drawn leaf never stays up above the simulation's ({_leafUp} frames)");
        Soft(_far == 0, $"within the sheet's distances of the simulation ({_far})");
        Soft(_worstRate <= 2.1, $"line and gangplank never change in one frame (fastest {_worstRate:0.00} a second)");
        Soft(boatBytes <= 16, $"the boats allocate nothing per frame ({boatBytes} B)");
        Soft(perFrame < Perf.AllocGate1x, $"a frame allocates under game-perf's 1x gate ({perFrame} B, gate {Perf.AllocGate1x})");
        Soft(_samples > 1000, $"enough boats sampled ({_samples})");
        LookReport();   // (BoatsTest.Look.cs)
        System.IO.File.WriteAllLines(ProjectSettings.GlobalizePath("res://../build/check-logs/boats-trace-" + (_seed == 1 ? "" : "s" + _seed + "-") + _fps + ".txt"), _trace);
        Notes.Add("first faults: " + string.Join(" | ", _firsts) + " counts: " + string.Join(", ", System.Linq.Enumerable.Select(_kinds, kv => kv.Key + "=" + kv.Value)));
        Notes.Add($"holds={_holds} held={_heldBehind} waitmoored={_waitWhileMoored} twobarges={_twoBarges}");
        GD.Print($"BOATS SUMMARY across={_worstAcross:0.000}; holds={_holds} held={_heldBehind} waitmoored={_waitWhileMoored} twobarges={_twoBarges}");
        Check(_soft.Count == 0, string.Join("; ", _soft) + " -- " + string.Join(" | ", _firsts) + " counts: " + string.Join(", ", System.Linq.Enumerable.Select(_kinds, kv => kv.Key + "=" + kv.Value)));
        Notes.Add($"seed={_seed} fps={_fps} frames={_frames} samples={_samples} step={_worstStep:0.000}/tick turn={_worstTurn * 180 / Math.PI:0.0}deg/tick across={_worstAcross:0.00} " +
                  $"holds={_holds} held={_heldBehind} waitmoored={_waitWhileMoored} twobarges={_twoBarges} unseen={land.UnitsUnseen - unseen0} lifts={land.Lifts - lifts0} loads={seen} bytes={perFrame} boatbytes={boatBytes}");
    }

    private async Task Watch(double gameSeconds)
    {
        double t0 = T.Time;
        for (int f = 0; f < 200000 && T.Time - t0 < gameSeconds; f++) { await Frames(1); Sample(); }
    }

    private void Fault(ref long counter, string kind, string what)
    {
        counter++;
        string k2 = kind + ":" + (what.Contains("turn") ? "turn" : what.Contains("sailing") ? "sail" : what.Contains("post") ? "post" : what.Contains("across") ? "across" : what.Contains("stepped") ? "step" : "other");
        _kinds[k2] = (_kinds.TryGetValue(k2, out var c) ? c : 0) + 1;
        if (!_first.ContainsKey(k2)) _first[k2] = what + $" t={T.Time:0.0}";
    }

    private void Sample()
    {
        _frames++;
        LookSample();   // (BoatsTest.Look.cs)
        var t = T; var b = Main.Boats; var c = b.Course;
        if (c == null) return;
        int n = t.BoatCount;
        if (_last.Length != n) { _last = new Vector2[n]; _lastH = new double[n]; _lastId = new int[n]; _lastLine = new float[n]; _lastPlank = new float[n]; for (int i = 0; i < n; i++) _lastId[i] = -2; }
        double now = t.Time - TownRules.Dt * (1 - Main.Driver.Alpha);
        double dt = double.IsNaN(_clock) ? 0 : now - _clock;
        _clock = now;
        // The scenes the watch must meet (the review): a boat held below the drawbridge with another close behind, a boat
        // waiting for a berth while another lies moored, and two barges on the river at once.
        int barges = 0, waiting = 0, moored = 0; bool held = false;
        // (round 5: the simulation holds a boat with its bow at the passage's edge, DrawRow + 1.35, until the leaf is up;
        // with one right of way in the landing reach the second boat held at the same time waits at the reach's gate)
        double stopRow = t.RiverPlan!.DrawRow + 1.8;
        for (int i = 0; i < n; i++)
        {
            var v = t.Boat(i);
            if (v.Phase == BoatPhase.Gone || v.Id < 0) continue;
            if (v.Kind == BoatKind.Barge) barges++;
            if (v.Phase == BoatPhase.Waiting) waiting++;
            if (v.Phase == BoatPhase.Moored) moored++;
            bool atLeaf = v.Phase == BoatPhase.Arriving && v.Speed == 0 && Math.Abs(v.Y - TownRulesRiver.BoatLength[(int)v.Kind] / 2 - stopRow) < 0.05;
            if (!atLeaf) continue;
            _holds++;
            for (int j = 0; j < n; j++)
            {
                var w = t.Boat(j);
                // (another boat standing below it at the same time: at a post or at the reach's gate)
                if (j != i && w.Phase is BoatPhase.Arriving or BoatPhase.Waiting && w.Speed == 0 && w.Y > v.Y && w.Y < T.StretchBottom + 6) held = true;
            }
        }
        // Nobody drawn on a raised leaf: a villager on the bridge while the drawn leaf is up beyond the simulation's.
        // (round 4: no exemption for a boat under the leaf: villagers have the bridge whenever the simulation lets them on)
        if (b.WalkerOnBridge(t) && Main.River.LiftShown > t.DrawbridgeAngle + 0.05)
            Fault(ref _walkerOnLeaf, "walker", $"villager on a leaf drawn {Main.River.LiftShown:0.00} (sim {t.DrawbridgeAngle:0.00})");
        // n6 round 9 (the code review): the drawn leaf is the simulation's between its last two ticks: never more than a
        // tick's lowering above the angle (a leaf stuck up fails).
        if (t.CrossingExists(RiverLinkKind.Drawbridge) && Main.River.LiftShown > t.DrawbridgeAngle + 1.2 * TownRules.Dt / t.LiftSeconds + 1e-3)
            Fault(ref _leafUp, "leafup", $"the leaf drawn {Main.River.LiftShown:0.000} above the simulation's {t.DrawbridgeAngle:0.000}");
        if (barges >= 2) _twoBarges++;
        if (waiting > 0 && moored > 0) _waitWhileMoored++;
        if (held) _heldBehind++;   // (also counted from the simulation's own holds)
        var land = b.Landing;
        if (!land.CraneWorking && Math.Abs(land.WheelAngle - _lastWheel) > 1e-6f && dt > 0) _wheelMoved++;
        _lastWheel = land.WheelAngle;
        float a = Main.Driver.Alpha;
        for (int i = 0; i < n; i++)
        {
            var v = t.Boat(i);
            var f = b.Follower(i);
            if (f == null || !b.Drawn(i)) { _lastId[i] = -2; continue; }
            var at = b.Shown(i);
            bool same = _lastId[i] == f.Id;
            if (same && dt > 0 && dt < 1.0)
            {
                double step = at.DistanceTo(_last[i]), turn = Math.Abs(CourseRiver.Wrap(b.ShownHeading(i) - _lastH[i]));
                _worstStep = Math.Max(_worstStep, step / dt * TownRules.Dt);
                _worstTurn = Math.Max(_worstTurn, turn / dt * TownRules.Dt);
                if (step > (TownRulesRiver.OpenRiverSpeed * _bend + 0.25) * dt + 0.02) Fault(ref _far, "far", $"boat {i} stepped {step:0.000} cells in {dt:0.000} s");
                if (turn > 100 * Math.PI / 180 * dt + 0.002) Fault(ref _far, "far", $"boat {i} turned {turn:0.000} rad in {dt:0.000} s");
                _worstRate = Math.Max(_worstRate, Math.Max(Math.Abs(b.LineOut(i) - _lastLine[i]), Math.Abs(b.PlankDown(i) - _lastPlank[i])) / dt);
            }
            _last[i] = at; _lastH[i] = b.ShownHeading(i); _lastId[i] = f.Id; _lastLine[i] = b.LineOut(i); _lastPlank[i] = b.PlankDown(i);
            _samples++;
            bool live = v.Id == f.Id && v.Phase != BoatPhase.Gone;
            if (live)
            {
                // n6 round 9 (the code review): the checks along the drawn course (never ahead of the simulation; behind by
                // at most a boat's length sailing, six cells in the turn, a length and six from a post) are gone with the
                // drawn course: the drawn boat is the simulation's and has no lag (docs/plans/n6/boats-progress.md).
                // n6 round 9 (was "across within 1.7 cells of the river's middle line": the drawn boat sailed a course of
                // its own): the drawn boat is the simulation's: within 0.01 cells of its place between its last two ticks.
                double sx = v.PrevX + (v.X - v.PrevX) * a, sy = v.PrevY + (v.Y - v.PrevY) * a;
                double off = Math.Sqrt((at.X - sx) * (at.X - sx) + (at.Y - sy) * (at.Y - sy));
                _worstAcross = Math.Max(_worstAcross, off);
                if (off > 0.01) Fault(ref _far, "far", $"boat {i} drawn {off:0.000} cells from the simulation's place");
            }
            Hull(f, at, _hc, 0, 0, b.ShownHeading(i));
            foreach (var p in _hc)
            {
                double y = p.Y;
                if (y < 0 || y > c.N - 1) continue;   // (the last row: boats come in over the map's edge)
                double w = c.WestAt(y), e = c.EastAt(y);
                double qc = (c.BerthY[0] + c.BerthY[1]) / 2;     // the quay: 18 m (9 cells) about its middle
                bool quay = y > qc - 4.5 && y < qc + 4.5;
                if (p.X < w + (quay ? c.Shape.QuayFace : 0) - 0.02 || p.X > e + 0.02) { Fault(ref _bank, "bank", $"boat {i} corner ({p.X:0.00},{y:0.00}) water {w:0.00}..{e:0.00}{(quay ? " quay" : "")} {v.Phase} heading {f.Heading:0.00} at ({f.X:0.00},{f.Y:0.00}) len {f.Length}"); break; }
            }
            Hull(f, at, _ha, b.IsBarge(i) ? b.SweepsOut(i) : 0, 0.1f, b.ShownHeading(i));
            // (the leaf as drawn: it is never lower than the simulation's and stays up while a drawn boat is at it)
            if (t.CrossingExists(RiverLinkKind.Drawbridge) && Main.River.LiftShown < 0.2f)
            {
                int dr = t.RiverPlan!.DrawRow;
                double lo = 1e9, hi = -1e9;
                foreach (var p in _ha) { lo = Math.Min(lo, p.Y); hi = Math.Max(hi, p.Y); }
                if (hi > dr + 0.02 && lo < dr + 1 - 0.02) Fault(ref _bridge, "leaf", $"boat {i} under the leaf drawn {Main.River.LiftShown:0.00} (sim {t.DrawbridgeAngle:0.00}) y {f.Y:0.00} v {f.Speed:0.00}");
            }
            for (int j = i + 1; j < n; j++)
            {
                var g = b.Follower(j);
                if (g == null || !b.Drawn(j)) continue;
                Hull(g, b.Shown(j), _hb, b.IsBarge(j) ? b.SweepsOut(j) : 0, 0.1f, b.ShownHeading(j));
                if (Overlap(_ha, _hb)) { Fault(ref _overlaps, "overlap", $"boats {i} ({v.Phase} v {f.Speed:0.00} len {f.Length}) and {j} ({t.Boat(j).Phase} v {g.Speed:0.00} len {g.Length} head {g.Heading:0.00}) at {at} and {b.Shown(j)}"); }
            }
        }
    }

    /// <summary>A hull's outline (cells): six points, the bow's point and shoulders and the stern's corners, the
    /// model's taper (rowboat.py's half outline: full beam from a third of the way forward to the stern).</summary>
    private static void Hull(BoatFollower f, Vector2 at, Vector2[] o, float sweeps = 0, float margin = 0.1f, double heading = double.NaN)
    {
        double hd = double.IsNaN(heading) ? f.Heading : heading;
        var fw = new Vector2((float)Math.Cos(hd), (float)Math.Sin(hd));
        var sd = new Vector2(-fw.Y, fw.X);
        // A little room round every hull (0.1 cells: boats never touch), and a barge's sweeps when they are out (they
        // trail aft and out 0.5 cells beyond the gunwale).
        float hl = (float)f.Length * 0.5f + margin, hb = (float)f.Beam + margin, sw = 0.5f * sweeps;
        o[0] = at + fw * hl;
        o[1] = at + fw * hl * 0.55f + sd * hb * 0.85f;
        o[2] = at - fw * hl * 0.85f + sd * (hb * 0.8f + sw);
        o[3] = at - fw * hl;
        o[4] = at - fw * hl * 0.85f - sd * (hb * 0.8f + sw);
        o[5] = at + fw * hl * 0.55f - sd * hb * 0.85f;
    }

    private static bool Overlap(Vector2[] A, Vector2[] B)
    {
        for (int s = 0; s < 2; s++)
        {
            var P = s == 0 ? A : B;
            for (int k = 0; k < P.Length; k++)
            {
                var e = P[(k + 1) % P.Length] - P[k];
                var ax = new Vector2(-e.Y, e.X);
                float amin = float.MaxValue, amax = float.MinValue, bmin = float.MaxValue, bmax = float.MinValue;
                foreach (var p in A) { float q = p.Dot(ax); amin = Math.Min(amin, q); amax = Math.Max(amax, q); }
                foreach (var p in B) { float q = p.Dot(ax); bmin = Math.Min(bmin, q); bmax = Math.Max(bmax, q); }
                if (amax < bmin || bmax < amin) return false;
            }
        }
        return true;
    }
}
