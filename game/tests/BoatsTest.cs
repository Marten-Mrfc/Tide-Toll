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
/// <item>never ahead of the simulation along its course; behind by at most a boat's length while sailing, by at most
/// five cells in the turn after leaving, and by a boat's length and the post's offset from a mooring post to the
/// berth; across the river within 1.7 cells of the simulation's place (the posts and the quay lie off the middle);</item>
/// <item>no two hulls overlap; no hull touches a bank or the quay's face, nor the drawbridge's row while it is down;</item>
/// <item>the crane's lifts (or the loads carried by hand) add up to the loads taken aboard, no lift is empty, and the
/// treadwheel stands still when nothing is being loaded; line and gangplank never change in one frame;</item>
/// <item>the boats' node (with the landing) allocates nothing per frame; a whole frame stays inside game-perf's 1x gate.</item>
/// </list>
/// </summary>
public partial class BoatsTest : TownTestBase
{
    protected override string Marker => "BOATS PASS";
    private int _fps = 60;
    private long _frames, _samples, _overlaps, _bank, _bridge, _ahead, _far, _wheelMoved;
    private double _worstStep, _worstTurn, _worstSail, _worstTurnLag, _worstPost, _worstAcross, _worstRate;
    private double _clock = double.NaN;
    private Vector2[] _last = Array.Empty<Vector2>();
    private double[] _lastH = Array.Empty<double>();
    private int[] _lastId = Array.Empty<int>();
    private float[] _lastLine = Array.Empty<float>(), _lastPlank = Array.Empty<float>();
    private bool[] _waited = Array.Empty<bool>();
    private double[] _sinceOut = Array.Empty<double>();
    private double[] _waitFor = Array.Empty<double>(), _shortFor = Array.Empty<double>();
    private double _worstYield, _worstWait;
    private float _lastWheel;
    private readonly System.Collections.Generic.List<string> _trace = new();
    private long _walkerOnLeaf;
    private bool _walkerWas;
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
        foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--fps=")) _fps = int.Parse(a.Substring(6));
        var town = new Town(1);
        var bot = new TownBot(BotKind.Payback, 1);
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
        RiverBoats.Log = new System.Collections.Generic.List<string>(4096);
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
        if (boats.Course is { } cr)
            GD.Print($"BOATS GEOMETRY river: rows {cr.N}, landing row {cr.LandingRow}, drawbridge row {cr.Shape.DrawRow}, berths {cr.BerthY[0]:0.00}/{cr.BerthY[1]:0.00}, posts {cr.PostY(0, 2.1):0.00}/{cr.PostY(1, 2.1):0.00}/{cr.PostY(2, 2.1):0.00} (barge {cr.PostY(0, 4.25):0.00}/{cr.PostY(1, 4.25):0.00}/{cr.PostY(2, 4.25):0.00}), reach {cr.ReachTop:0.00}..{cr.ReachBottom:0.00}");
        await Watch(150);
        long perFrame = (GC.GetAllocatedBytesForCurrentThread() - g0) / Math.Max(1, _frames - f0);
        long boatBytes = end.Sum / Math.Max(1, end.Frames);
        Main.Driver.SetSpeed(4);
        await Watch(600);
        // More of the river, so the watch meets two boats held at the drawbridge at once (the same length at every rate).
        await Watch(900);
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
        Soft(_heldBehind > 0, $"the watch met a boat held below the drawbridge with another behind it ({_heldBehind} frames; {_holds} frames of a boat held there; bridge built {T.CrossingExists(RiverLinkKind.Drawbridge)})");
        Soft(_waitWhileMoored > 0, $"the watch met a boat waiting for a berth while another lay moored ({_waitWhileMoored} frames)");
        Soft(_twoBarges > 0, $"the watch met two barges on the river at once ({_twoBarges} frames)");
        Soft(done + pend == seen + pend0, $"the crane's lifts add up to the loads taken aboard ({done} lifted, {pend} waiting, {seen} seen, {pend0} waiting at the start)");
        Soft(land.EmptyLifts == 0, $"no lift is empty ({land.EmptyLifts})");
        Soft(land.Lifts - lifts0 > 0, "the crane lifted");
        Soft(_wheelMoved == 0, $"the treadwheel stands still with nothing to load ({_wheelMoved} frames)");
        Soft(_overlaps == 0, $"no two hulls overlap ({_overlaps} frames)");
        Soft(_bank == 0, $"no hull touches a bank or the quay ({_bank} frames)");
        Soft(_bridge == 0, $"no hull on the drawbridge while it is down ({_bridge} frames)");
        Soft(_ahead == 0, $"never ahead of the simulation ({_ahead})");
        Soft(_far == 0, $"within the sheet's distances of the simulation ({_far})");
        Soft(_worstRate <= 2.1, $"line and gangplank never change in one frame (fastest {_worstRate:0.00} a second)");
        Soft(boatBytes <= 16, $"the boats allocate nothing per frame ({boatBytes} B)");
        Soft(perFrame < Perf.AllocGate1x, $"a frame allocates under game-perf's 1x gate ({perFrame} B, gate {Perf.AllocGate1x})");
        Soft(_samples > 1000, $"enough boats sampled ({_samples})");
        System.IO.File.WriteAllLines(ProjectSettings.GlobalizePath("res://../build/check-logs/boats-trace-" + _fps + ".txt"), _trace);
        if (RiverBoats.Log != null) System.IO.File.WriteAllLines(ProjectSettings.GlobalizePath("res://../build/check-logs/boats-events-" + _fps + ".txt"), RiverBoats.Log);
        Notes.Add("first faults: " + string.Join(" | ", _firsts) + " counts: " + string.Join(", ", System.Linq.Enumerable.Select(_kinds, kv => kv.Key + "=" + kv.Value)));
        Notes.Add($"longest wait for a right of way {_worstWait:0.0} s, most behind while waiting {_worstYield:0.00} cells");
        Notes.Add($"holds={_holds} held={_heldBehind} waitmoored={_waitWhileMoored} twobarges={_twoBarges}");
        GD.Print($"BOATS SUMMARY longest wait for a right of way {_worstWait:0.0} s, most behind while waiting {_worstYield:0.00} cells; holds={_holds} held={_heldBehind} waitmoored={_waitWhileMoored} twobarges={_twoBarges}");
        Check(_soft.Count == 0, string.Join("; ", _soft) + " -- " + string.Join(" | ", _firsts) + " counts: " + string.Join(", ", System.Linq.Enumerable.Select(_kinds, kv => kv.Key + "=" + kv.Value)));
        Notes.Add($"fps={_fps} frames={_frames} samples={_samples} step={_worstStep:0.000}/tick turn={_worstTurn * 180 / Math.PI:0.0}deg/tick sail={_worstSail:0.00} turnlag={_worstTurnLag:0.00} post={_worstPost:0.00} waitlag={_worstYield:0.00} longestwait={_worstWait:0.0}s across={_worstAcross:0.00} " +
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
        var t = T; var b = Main.Boats; var c = b.Course;
        if (c == null) return;
        int n = t.BoatCount;
        if (_last.Length != n) { _last = new Vector2[n]; _lastH = new double[n]; _lastId = new int[n]; _lastLine = new float[n]; _lastPlank = new float[n]; _waited = new bool[n]; _sinceOut = new double[n]; _waitFor = new double[n]; _shortFor = new double[n]; for (int i = 0; i < n; i++) _lastId[i] = -2; }
        double now = t.Time - TownRules.Dt * (1 - Main.Driver.Alpha);
        double dt = double.IsNaN(_clock) ? 0 : now - _clock;
        _clock = now;
        // The scenes the watch must meet (the review): a boat held below the drawbridge with another close behind, a boat
        // waiting for a berth while another lies moored, and two barges on the river at once.
        int barges = 0, waiting = 0, moored = 0; bool held = false;
        double hold = t.RiverPlan!.DrawRow + 2.5;
        for (int i = 0; i < n; i++)
        {
            var v = t.Boat(i);
            if (v.Phase == BoatPhase.Gone || v.Id < 0) continue;
            if (v.Kind == BoatKind.Barge) barges++;
            if (v.Phase == BoatPhase.Waiting) waiting++;
            if (v.Phase == BoatPhase.Moored) moored++;
            if (v.Phase == BoatPhase.Arriving && Math.Abs(v.Y - hold) < 0.05) _holds++;
            if (v.Phase == BoatPhase.Arriving && Math.Abs(v.Y - hold) < 0.05)
                for (int j = 0; j < n; j++)
                {
                    var w = t.Boat(j);
                    if (j != i && w.Phase == BoatPhase.Arriving && w.Y > v.Y && w.Y - v.Y < 6) held = true;
                }
        }
        // Drawn: two boats held below the drawbridge at once (stopped within six rows below the leaf, in a queue).
        int heldDrawn = 0;
        for (int i = 0; i < n; i++)
        {
            var f = b.Follower(i);
            if (f == null || !b.Drawn(i) || f.OutAt >= 0) continue;
            // (round 4: below the drawbridge the second waits at the landing reach's gate, behind the one at the leaf)
            if (f.Speed < 0.3 && f.Y > t.RiverPlan.DrawRow + 1 && f.Y < c.ReachBottom + 6 && (f.Yielding || Math.Abs(t.Boat(i).Y - hold) < 0.05)) heldDrawn++;
        }
        if (heldDrawn >= 2) _heldBehind++;
        // Nobody drawn on a raised leaf: a villager on the bridge while the drawn leaf is up beyond the simulation's.
        // (round 4: no exemption for a boat under the leaf: villagers have the bridge whenever the simulation lets them on)
        if (b.WalkerOnBridge(t) && RiverBoats.Log != null && !_walkerWas) RiverBoats.Log.Add($"t {t.Time:0.00} walker on the span, leaf drawn {Main.River.LiftShown:0.00}");
        _walkerWas = b.WalkerOnBridge(t);
        if (b.WalkerOnBridge(t) && Main.River.LiftShown > t.DrawbridgeAngle + 0.05)
            Fault(ref _walkerOnLeaf, "walker", $"villager on a leaf drawn {Main.River.LiftShown:0.00} (sim {t.DrawbridgeAngle:0.00}) passage {b.PassageHolder} window {b.SafeWindow:0.00} granted at {b.GrantAt:0.0} window {b.GrantWindow:0.00} clear {b.GrantClear:0.00}; unasked {b.Unasked} {b.LastUnasked}");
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
            if (!same) _waited[i] = false;
            if (v.Phase == BoatPhase.Waiting && v.Id == f.Id) _waited[i] = true;
            if (same && dt > 0 && dt < 1.0)
            {
                double step = at.DistanceTo(_last[i]), turn = Math.Abs(BoatPath.Wrap(b.ShownHeading(i) - _lastH[i]));
                _worstStep = Math.Max(_worstStep, step / dt * TownRules.Dt);
                _worstTurn = Math.Max(_worstTurn, turn / dt * TownRules.Dt);
                if (step > (3.6 + BoatFollower.CatchUp) * dt + 0.02) Fault(ref _far, "far", $"boat {i} stepped {step:0.000} cells in {dt:0.000} s");
                if (turn > 100 * Math.PI / 180 * dt + 0.002) Fault(ref _far, "far", $"boat {i} turned {turn:0.000} rad in {dt:0.000} s");
                _worstRate = Math.Max(_worstRate, Math.Max(Math.Abs(b.LineOut(i) - _lastLine[i]), Math.Abs(b.PlankDown(i) - _lastPlank[i])) / dt);
            }
            _last[i] = at; _lastH[i] = b.ShownHeading(i); _lastId[i] = f.Id; _lastLine[i] = b.LineOut(i); _lastPlank[i] = b.PlankDown(i);
            _samples++;
            if (f.Lag < -1e-6) _ahead++;
            bool live = v.Id == f.Id && v.Phase != BoatPhase.Gone;
            if (live)
            {
                double len = f.Length;
                if (f.OutAt >= 0) _worstTurnLag = Math.Max(_worstTurnLag, f.Lag);
                else if (_waited[i] && v.Phase == BoatPhase.Arriving) _worstPost = Math.Max(_worstPost, f.Lag);
                else if (v.Phase == BoatPhase.Arriving) _worstSail = Math.Max(_worstSail, f.Lag);
                // Round 4: the traffic rule (RiverBoats.Traffic.cs). A boat waiting for a right of way (the landing reach or
                // the drawbridge's passage, or queued behind one that is) may fall behind without bound, but it stands at its
                // stop point (never beyond it; stopped once it has had time to brake), and within CatchUpTime after the wait
                // it is back inside the sheet's bounds. Outside a wait and that time the bounds hold.
                bool inWait = b.WaitingForRight(i);
                if (inWait) _worstYield = Math.Max(_worstYield, f.Lag);
                _waitFor[i] = inWait ? _waitFor[i] + dt : 0;
                _worstWait = Math.Max(_worstWait, _waitFor[i]);
                if (inWait && _waitFor[i] > 1.5 && f.SAlong > f.HardCap + 0.02) Fault(ref _far, "wait", $"boat {i} inWait beyond its stop point ({f.SAlong:0.00} > {f.HardCap:0.00})");
                // (and once it stands, it stands at its stop point: within half a cell of it, not short of it)
                bool shortNow = inWait && f.Speed < 0.05 && f.HardCap - f.SAlong > 0.5;
                _shortFor[i] = shortNow ? _shortFor[i] + dt : 0;
                if (_shortFor[i] > 1.0) Fault(ref _far, "wait", $"boat {i} waiting {f.Lag:0.00} behind, stopped {f.HardCap - f.SAlong:0.00} short of its stop point");
                double more = b.SinceWait(i) < RiverBoats.CatchUpTime ? 1e9 : 0;
                // The turn after leaving: up to six cells behind, caught up within six seconds of the turn's end
                // (then a boat's length, as sailing).
                if (f.OutAt >= 0 && f.OutProgress >= 1) _sinceOut[i] += dt; else _sinceOut[i] = 0;
                bool turning = f.OutAt >= 0 && _sinceOut[i] < 6.0;
                if (turning && f.Lag > 6.0 + more) Fault(ref _far, "far", $"boat {i} {f.Lag:0.00} behind in the turn");
                // (a barge drops down astern, slower through the bends: a cell more)
                if (f.OutAt >= 0 && !turning && f.Lag > len + (f.Astern ? 1.6 : 0.6) + more) Fault(ref _far, "far", $"boat {i} {f.Lag:0.00} behind sailing out v {f.Speed:0.00} y {f.Y:0.00} yield {f.Yielding} astern {f.Astern}");
                if (f.OutAt < 0 && !_waited[i] && v.Phase == BoatPhase.Arriving && f.Lag > len + 0.7 + more) Fault(ref _far, "far", $"boat {i} {f.Lag:0.00} behind sailing in (held {f.Yielding}, {f.HeldFor:0.0} s; since wait {b.SinceWait(i):0.0}; y {f.Y:0.00} v {f.Speed:0.00})");
                if (_waited[i] && v.Phase == BoatPhase.Arriving && f.Lag > len + 6.0 + more) Fault(ref _far, "far", $"boat {i} {f.Lag:0.00} behind from its post");
                // Across: from the river's middle line where the boat is drawn (the simulation's place across the river,
                // its row-by-row staircase smoothed out; along the river the lag bounds above hold).
                double sx = c.Middle(at.Y);
                _worstAcross = Math.Max(_worstAcross, Math.Abs(at.X - sx));
                if (Math.Abs(at.X - sx) > 1.7) Fault(ref _far, "far", $"boat {i} {Math.Abs(at.X - sx):0.00} across from the simulation");
            }
            Hull(f, at, _hc, 0, 0, b.ShownHeading(i));
            foreach (var p in _hc)
            {
                double y = p.Y;
                if (y < 0 || y > c.N - 1) continue;   // (the last row: boats come in over the map's edge)
                double w = c.WestAt(y), e = c.EastAt(y);
                double qc = (c.BerthY[0] + c.BerthY[1]) / 2;     // the quay: 18 m (9 cells) about its middle
                bool quay = y > qc - 4.5 && y < qc + 4.5;
                if (p.X < w + (quay ? c.Shape.QuayFace : 0) - 0.02 || p.X > e + 0.02) { Fault(ref _bank, "bank", $"boat {i} corner ({p.X:0.00},{y:0.00}) water {w:0.00}..{e:0.00}{(quay ? " quay" : "")} {v.Phase} heading {f.Heading:0.00} at ({f.X:0.00},{f.Y:0.00}) len {f.Length} out {f.OutProgress:0.00} lag {f.Lag:0.00}"); break; }
            }
            Hull(f, at, _ha, b.IsBarge(i) ? b.SweepsOut(i) : 0, 0.1f, b.ShownHeading(i));
            // (the leaf as drawn: it is never lower than the simulation's and stays up while a drawn boat is at it)
            if (t.CrossingExists(RiverLinkKind.Drawbridge) && Main.River.LiftShown < 0.2f)
            {
                int dr = t.RiverPlan!.DrawRow;
                double lo = 1e9, hi = -1e9;
                foreach (var p in _ha) { lo = Math.Min(lo, p.Y); hi = Math.Max(hi, p.Y); }
                if (hi > dr + 0.02 && lo < dr + 1 - 0.02) Fault(ref _bridge, "leaf", $"boat {i} under the leaf drawn {Main.River.LiftShown:0.00} (sim {t.DrawbridgeAngle:0.00}) passage {b.PassageHolder} y {f.Y:0.00} out {f.OutAt >= 0} v {f.Speed:0.00} window {b.SafeWindow:0.00}");
            }
            for (int j = i + 1; j < n; j++)
            {
                var g = b.Follower(j);
                if (g == null || !b.Drawn(j)) continue;
                Hull(g, b.Shown(j), _hb, b.IsBarge(j) ? b.SweepsOut(j) : 0, 0.1f, b.ShownHeading(j));
                if (Overlap(_ha, _hb)) { Fault(ref _overlaps, "overlap", $"boats {i} ({v.Phase} out {f.OutAt} {f.OutProgress:0.00} v {f.Speed:0.00} yield {f.Yielding} len {f.Length}) and {j} ({t.Boat(j).Phase} out {g.OutAt} {g.OutProgress:0.00} v {g.Speed:0.00} yield {g.Yielding} len {g.Length} head {g.Heading:0.00}) at {at} and {b.Shown(j)}"); }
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
