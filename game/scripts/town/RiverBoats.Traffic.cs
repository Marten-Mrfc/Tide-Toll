using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// Night 6, round 4: the drawn boats' one traffic rule (drawing only; the simulation's boats pass through each other).
/// The river has two single-file stretches, each with one right of way held by at most one boat at a time:
/// <list type="bullet">
/// <item><b>the landing reach</b>, from the gate below the lowest mooring post (<see cref="CourseRiver.ReachBottom"/>) to
/// the upper end of the quay (<see cref="CourseRiver.ReachTop"/>): at most one boat is under way in it; every other boat
/// in it lies moored at a berth or a post, out of the channel. A boat that wants to move in it (come in from the gate,
/// leave its berth or post, go from a post to a berth) takes the reach when it is free and gives it back when it lies
/// moored or is out past the gate. Who goes first when several want it: boats going out, then boats coming in; then the
/// lower boat number (after a jump, a boat already under way in it goes first).</item>
/// <item><b>the drawbridge's passage</b>, between the two stop points either side of the leaf (inside the reach, so only
/// the reach's holder can ask for it): the boat takes it only when the drawn leaf is fully up and it can be through
/// before any villager could step onto the span; the drawn leaf does not start down while a hull is in the passage.</item>
/// </list>
/// Everywhere a boat keeps a boat length off any boat in its own path (head on, the one coming in holds). Each hold is a
/// stop point (<see cref="BoatFollower.HardCap"/>) the boat eases to. Villagers have the bridge whenever the simulation
/// lets them on: the drawn leaf is above the simulation's only while no villager can reach the span before it is down
/// again (<see cref="SafeWindow"/>), so nobody is drawn on a raised leaf and no hull lies under a lowered one.
/// </summary>
public partial class RiverBoats
{
    private int _reach = -1, _passage = -1;
    private bool[] _waitRight = Array.Empty<bool>();
    private int[] _behind = Array.Empty<int>();
    private double[] _sinceWait = Array.Empty<double>();
    /// <summary>After a wait for a right of way the boat is back within the sheet's bounds of the simulation within this
    /// many game seconds (it sails at up to 4 cells a second to a simulation's boat that lies at its berth or post, or
    /// sails on at 3 and leaves the map; the longest way after a wait, the gate to the upper berth, is about 24 cells).</summary>
    public const double CatchUpTime = 15.0;
    private float _leaf, _leafPrev;
    private bool _leafWanted;
    private double _wantClear;
    /// <summary>The drawn leaf's own lift and fall (seconds for the whole way), and the time kept in hand.</summary>
    public const double LeafUpTime = 1.0, LeafDownTime = 0.8, LeafMargin = 0.4;
    /// <summary>A villager's fastest walk (cells a second): the fastest seen this run, with a tenth in hand.</summary>
    public double WalkMax => Math.Max(TownRules.BaseSpeed, _walkSeen) * 1.1;
    private double _walkSeen;
    private double[] _vx = Array.Empty<double>(), _vy = Array.Empty<double>();
    private long _vTick = -1;

    /// <summary>Per tick: the fastest any villager has walked this run (cells a second; a step of more than a cell in
    /// a tick, in or out of a door, is not a walk), so the window uses the town's real pace.</summary>
    private void WalkTick(Town t)
    {
        int n = t.VillagerCount;
        if (_vx.Length < n) { int m = Math.Max(n, _vx.Length * 2); _vx = new double[m]; _vy = new double[m]; _vTick = -1; }
        bool prev = _vTick == t.Tick - 1;
        for (int i = 0; i < n; i++)
        {
            var v = t.Villager(i);
            if (prev)
            {
                double d = Math.Sqrt((v.X - _vx[i]) * (v.X - _vx[i]) + (v.Y - _vy[i]) * (v.Y - _vy[i]));
                if (d < 1.0) _walkSeen = Math.Max(_walkSeen, d / TownRules.Dt);
            }
            _vx[i] = v.X; _vy[i] = v.Y;
        }
        _vTick = t.Tick;
    }

    /// <summary>The boat under way in the landing reach (-1: none), and the one in the drawbridge's passage.</summary>
    public int ReachHolder => _reach;
    public int PassageHolder => _passage;
    /// <summary>Whether boat i is held waiting for a right of way (the reach or the passage), or queued behind a boat that
    /// is: the only time it may fall further behind the simulation than the sheet's bounds.</summary>
    public bool WaitingForRight(int i) => i < _waitRight.Length && _waitRight[i];
    /// <summary>Game seconds since boat i last waited for a right of way (large when it never did on this visit).</summary>
    public double SinceWait(int i) => i < _sinceWait.Length ? _sinceWait[i] : 1e9;
    /// <summary>A new boat in slot i: it has not waited yet.</summary>
    private void WaitReset(int i) { if (i < _sinceWait.Length) _sinceWait[i] = 1e9; }
    /// <summary>A drawn hull is in the drawbridge's passage now (the leaf stays up for it).</summary>
    public bool BoatUnderLeaf => _passage >= 0;
    /// <summary>A drawn boat is in the passage or waits at its stop point.</summary>
    public bool AtBridge => _passage >= 0 || _leafWanted;
    /// <summary>The least time (game seconds) before any villager could set foot on the drawbridge's span: the
    /// simulation lets walkers on only once its leaf is down and no boat of its own is near, and a villager must walk
    /// there. 0 when one is on it.</summary>
    public double SafeWindow { get; private set; }
    /// <summary>For tests: the last grant of the passage (the window then, the time foreseen to be through, when), and
    /// hulls found in the passage without it (after a jump).</summary>
    public double GrantWindow, GrantClear, GrantAt;
    public int Unasked;
    /// <summary>For tests (off in the game): the passage's and the reach's events, as words.</summary>
    public static System.Collections.Generic.List<string>? Log;
    private void Note(Town t, string what) => Log?.Add($"t {t.Time:0.00} {what} leaf {_leaf:0.00} sim {t.DrawbridgeAngle:0.00} window {SafeWindow:0.00}");
    public string LastUnasked = "";

    /// <summary>Rows of the leaf's footprint (the span).</summary>
    private double SpanTop => _river!.Shape.DrawRow - 0.2;
    private double SpanBottom => _river!.Shape.DrawRow + 1.2;
    private const double StopOff = 0.15, StopSlack = 0.15;
    private bool _granted;

    /// <summary>One fixed step: every boat's stop point from the rule (in boat order, the same at every frame rate).</summary>
    private void Traffic(Town t)
    {
        int n = _f.Length;
        if (_waitRight.Length != n) { _waitRight = new bool[n]; _behind = new int[n]; _sinceWait = new double[n]; Array.Fill(_sinceWait, 1e9); _reach = -1; _passage = -1; }
        for (int i = 0; i < n; i++) { _f[i].HardCap = double.MaxValue; _waitRight[i] = false; _behind[i] = -1; }
        if (_river == null) return;
        double top = _river.ReachTop, gate = _river.ReachBottom;
        bool bridge = _river.Shape.DrawRow >= 0 && t.CrossingExists(RiverLinkKind.Drawbridge);
        SafeWindow = bridge ? Window(t) : 1e9;

        // The reach: give it back, then give it to the first who wants it.
        if (_reach >= 0 && _reach < n && !DestFree(_reach) && _f[_reach].SAlong <= _f[_reach].PieceStart + 0.05 && _f[_reach].Y - _f[_reach].Length / 2 < gate)
        { if (Log != null) Note(t, $"reach given back by {_reach}: its berth is still taken"); _reach = -1; }
        if (_reach >= 0 && (_reach >= n || !NeedsReach(_reach, top, gate))) { if (Log != null) Note(t, $"reach given back by {_reach}"); _reach = -1; }
        if (_reach < 0)
        {
            int best = -1;
            for (int i = 0; i < n; i++)
                if (Afloat(i) && NeedsReach(i, top, gate) && DestFree(i) && (best < 0 || Before(i, best))) best = i;
            _reach = best;
            if (best >= 0 && Log != null) Note(t, $"reach to {best} y {_f[best].Y:0.00} out {_f[best].GoingOut} lying {_f[best].Lying} underway {Underway(best)}");
        }
        for (int i = 0; i < n; i++)
        {
            if (i == _reach || !Afloat(i) || !NeedsReach(i, top, gate)) continue;
            var f = _f[i];
            double lo = f.Y - f.Length / 2;
            // below the gate: stop with the bow at it; in the reach: stay where it lies (the start of the piece the
            // simulation has given it: its berth or post)
            f.HardCap = lo >= gate ? f.SAlong + Math.Max(0, lo - gate - 0.1) : Math.Max(f.PieceStart, f.SAlong);
            _waitRight[i] = true;
        }

        if (_reach >= 0 && !DestFree(_reach) && !_f[_reach].GoingOut)
        {
            var f = _f[_reach];
            f.HardCap = Math.Min(f.HardCap, Math.Max(f.PieceStart, f.SAlong));
            _waitRight[_reach] = true;
        }

        // The drawbridge's passage (only the reach's holder comes to it).
        _leafWanted = false; _wantClear = 0;
        if (!bridge) _passage = -1;
        else
        {
            if (_passage >= 0 && (_passage >= n || !Afloat(_passage) || (!InPassage(_f[_passage]) && ToStop(_f[_passage]) < -0.05))) { if (Log != null) Note(t, $"passage given back by {_passage}"); _passage = -1; }
            for (int i = 0; i < n; i++)
            {
                if (i == _passage || !Afloat(i)) continue;
                var f = _f[i];
                if (InPassage(f))
                {
                    // (already there without the passage: a jump, a load; counted for the tests)
                    if (_passage < 0) { _passage = i; _granted = false; Unasked++; LastUnasked = $"boat {i} y {f.Y:0.00} v {f.Speed:0.00} out {f.GoingOut} t {t.Time:0.0}"; if (Log != null) Note(t, "unasked " + LastUnasked); }
                    continue;
                }
                double toStop = ToStop(f);
                if (toStop < -0.05 || toStop > f.Speed * f.Speed / (2 * 4.0) + 3.0) continue;
                double through = toStop + (SpanBottom - SpanTop) + 2 * StopOff + f.Length + 0.1;
                bool whole = f.Want >= f.SAlong + through;
                double clear = ClearTime(f, through);
                if (_passage < 0 && whole && _leaf >= 1.2f - 1e-3f && SafeWindow >= clear + LeafDownTime + LeafMargin) { _passage = i; _granted = true; GrantWindow = SafeWindow; GrantClear = clear; GrantAt = t.Time; if (Log != null) Note(t, $"passage to {i} y {f.Y:0.00} v {f.Speed:0.00} out {f.GoingOut} clear {clear:0.00}"); continue; }
                f.HardCap = Math.Min(f.HardCap, f.SAlong + Math.Max(0, toStop - StopSlack));
                _waitRight[i] = true;
                if (whole && _passage < 0) { _leafWanted = true; _wantClear = Math.Max(_wantClear, clear); }
            }
        }

        // Everywhere: a boat length off any boat in its own path (lying boats, and boats at rest in the reach waiting for
        // it, are out of the channel: at their berths and posts).
        for (int i = 0; i < n; i++)
        {
            if (!Afloat(i) || AtRest(i, top, gate)) continue;
            var fi = _f[i];
            for (int j = 0; j < n; j++)
            {
                if (j == i || !Afloat(j) || AtRest(j, top, gate)) continue;
                var fj = _f[j];
                double stop = (fi.Speed * fi.Speed + fj.Speed * fj.Speed) / (2 * 4.0) + 0.5;
                double along = Ahead(fi, fj, stop);
                if (along >= 0 && (Ahead(fj, fi, stop) < 0 || Yields(i, j)))
                {
                    // the stop point: a boat length (both half-lengths and 0.6) short of it
                    fi.HardCap = Math.Min(fi.HardCap, fi.SAlong + Math.Max(0, along - (fi.Length + fj.Length) / 2 - 0.6));
                    _behind[i] = j;
                }
            }
        }
        // Queued behind a boat that waits for a right of way is waiting for it too.
        for (int k = 0; k < n; k++)
            for (int i = 0; i < n; i++)
                if (!_waitRight[i] && _behind[i] >= 0 && _waitRight[_behind[i]]) _waitRight[i] = true;
        for (int i = 0; i < n; i++) _sinceWait[i] = _waitRight[i] ? 0 : _sinceWait[i] + SubStep;
    }

    /// <summary>A drawn boat on its course (not finished).</summary>
    private bool Afloat(int i) => i < _f.Length && _on[i] && _f[i].P.Count > 0 && !_f[i].Done;

    /// <summary>Whether boat i needs the reach: not lying, and in it, or coming up to its gate from below.</summary>
    private bool NeedsReach(int i, double top, double gate)
    {
        if (!Afloat(i)) return false;
        var f = _f[i];
        if (f.Lying) return false;
        double lo = f.Y - f.Length / 2, hi = f.Y + f.Length / 2;
        if (hi > top && lo < gate) return true;
        if (f.GoingOut) return false;                                    // going out past the gate: done with it
        return lo >= gate && lo - gate < f.Speed * f.Speed / (2 * 4.0) + 2.0 && f.Want > f.SAlong + 1e-3;
    }

    /// <summary>The order of the reach: going out first, then coming in; then the lower boat number.</summary>
    private bool Before(int i, int j)
    {
        // (a boat already under way in the reach first: it cannot stop in the channel; only after a jump are two so)
        bool iu = Underway(i), ju = Underway(j);
        if (iu != ju) return iu;
        bool io = _f[i].GoingOut, jo = _f[j].GoingOut;
        if (io != jo) return io;
        return _f[i].Id < _f[j].Id;
    }

    /// <summary>Lying at a berth or post, or in the reach without it (so standing where it lay).</summary>
    private bool AtRest(int i, double top, double gate)
    {
        var f = _f[i];
        if (f.Lying) return true;
        return i != _reach && f.Y + f.Length / 2 > top && f.Y - f.Length / 2 < gate;
    }

    /// <summary>A boat coming in takes the reach only when no other drawn boat still lies at (or is leaving) the berth or
    /// post it is going to.</summary>
    private bool DestFree(int i)
    {
        var f = _f[i];
        if (f.GoingOut || _river == null) return true;
        bool berth = f.Berth >= 0;
        double dy = berth ? _river.BerthY[f.Berth] : _river.PostY(Math.Max(0, f.Slot), f.Length);
        for (int j = 0; j < _f.Length; j++)
        {
            if (j == i || !Afloat(j)) continue;
            var g = _f[j];
            if (berth ? g.Berth != f.Berth : g.Berth >= 0 || g.Slot != f.Slot) continue;
            if (Math.Abs(g.Y - dy) < (g.Length + f.Length) / 2 + 0.5) return false;
        }
        return true;
    }

    private bool Underway(int i)
    {
        var f = _f[i];
        return f.SAlong > f.PieceStart + 0.05 && f.Y + f.Length / 2 > _river!.ReachTop && f.Y - f.Length / 2 < _river.ReachBottom;
    }

    /// <summary>The hull overlaps the passage (the span and the stop points' margins).</summary>
    private bool InPassage(BoatFollower f)
    {
        double lo = f.Y - f.Length / 2, hi = f.Y + f.Length / 2;
        return hi > SpanTop - StopOff + 1e-6 && lo < SpanBottom + StopOff - 1e-6;
    }

    /// <summary>Along its way, from its leading end (the bow, or the stern going astern) to the passage's stop point.</summary>
    private double ToStop(BoatFollower f)
    {
        bool up = !f.GoingOut;
        return up ? (f.Y - f.Length / 2) - (SpanBottom + StopOff) : (SpanTop - StopOff) - (f.Y + f.Length / 2);
    }

    /// <summary>The longest the boat can take to cover d cells of its course from now (speeding up at its rate to the
    /// course's speed there, no faster than the slowest of it), with a tenth in hand.</summary>
    private double ClearTime(BoatFollower f, double d)
    {
        double v = f.Speed, s = f.SAlong, time = 0, k = f.R.Shape.Accel;
        for (double gone = 0; gone < d; gone += 0.25)
        {
            f.P.Point(Math.Min(f.P.End, s + gone), out _, out _, out _, out double vc);
            double step = Math.Min(0.25, d - gone);
            double vn = Math.Min(Math.Max(0.3, vc), Math.Sqrt(v * v + 2 * k * step));
            time += step / Math.Max(0.3, 0.5 * (v + vn));
            v = vn;
        }
        return time * 1.1;
    }

    /// <summary>The least time before a villager could set foot on the span (see <see cref="SafeWindow"/>).</summary>
    private double Window(Town t)
    {
        int dr = _river!.Shape.DrawRow;
        double dy = dr + 0.5, bs = TownRulesRiver.BoatSpeed, tw = 0;
        bool want = false;
        for (int i = 0; i < t.BoatCount; i++)
        {
            var b = t.Boat(i);
            if (b.Phase == BoatPhase.Arriving && b.Y > dy - 1 && b.Y < dy + 6) { want = true; tw = Math.Max(tw, (b.Y - (dy - 1)) / bs); }
            if (b.Phase == BoatPhase.Leaving && b.Y < dy + 1 && b.Y > dy - 6) { want = true; tw = Math.Max(tw, (dy + 1 - b.Y) / bs); }
        }
        double lift = t.DrawbridgeAngle / 1.2;
        double sim = lift <= 0 && !want ? 0 : (want ? tw : 0) + lift * t.LiftSeconds;
        double w = _river.WestAt(dr + 0.5) - 0.3, e = _river.EastAt(dr + 0.5) + 0.3, near = double.MaxValue;
        for (int i = 0; i < t.VillagerCount; i++)
        {
            var v = t.Villager(i);
            double dx = v.X < w ? w - v.X : v.X > e ? v.X - e : 0;
            double dyy = v.Y < SpanTop ? SpanTop - v.Y : v.Y > SpanBottom ? v.Y - SpanBottom : 0;
            near = Math.Min(near, Math.Sqrt(dx * dx + dyy * dyy));
        }
        if (near <= 0) return 0;
        return Math.Max(sim, near / WalkMax);
    }

    /// <summary>Per tick: the drawbridge's leaf as drawn. Never lower than the simulation's; held up while a hull is in
    /// the passage; raised ahead of the simulation's for a boat at the stop point only while it can go up, let the boat
    /// through and come down before any villager could reach the span; otherwise down toward the simulation's angle.</summary>
    private void LeafTick(Town t)
    {
        _leafPrev = _leaf;
        WalkTick(t);
        float sim = (float)t.DrawbridgeAngle;
        float dt = (float)TownRules.Dt;
        if (_river == null || _river.Shape.DrawRow < 0 || !t.CrossingExists(RiverLinkKind.Drawbridge)) { _leaf = sim; return; }
        float up = 1.2f / (float)LeafUpTime * dt, down = 1.2f / (float)LeafDownTime * dt;
        // (a hull found in the passage without asking, after a jump: the leaf goes up for it only while nobody is on
        // the span; villagers have the bridge whenever the simulation lets them on)
        if (_passage >= 0 && (_granted || SafeWindow > 0)) _leaf = Mathf.MoveToward(_leaf, 1.2f, up);
        else if (_leafWanted && SafeWindow >= (1.2 - _leaf) / 1.2 * LeafUpTime + _wantClear + LeafDownTime + LeafMargin + TownRules.Dt)
            _leaf = Mathf.MoveToward(_leaf, 1.2f, up);
        else _leaf = Mathf.MoveToward(_leaf, sim, down);
        _leaf = Math.Max(sim, _leaf);
    }

    /// <summary>For tests: whether a villager stands on the drawbridge's span (map cells, with a margin).</summary>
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

    /// <summary>The leaf as drawn this frame (between the last two ticks), never lower than the simulation's angle.</summary>
    public float LeafShown(float a, float sim) => Math.Max(sim, _leafPrev + (_leaf - _leafPrev) * a);

    /// <summary>For tests: the drawn (interpolated) bow of boat i.</summary>
    public double[] DrawnHeading = Array.Empty<double>();

    /// <summary>How far ahead (-1: not) boat j lies in boat i's path: ahead along the way i moves (its bow, or its stern going
    /// astern), within both half-lengths, 0.8 cells and the stopping distance, and closer across than both beams and 0.3.</summary>
    private static double Ahead(BoatFollower fi, BoatFollower fj, double stop)
    {
        double ux = Math.Cos(fi.Heading), uy = Math.Sin(fi.Heading);
        if (fi.Astern && fi.GoingOut) { ux = -ux; uy = -uy; }
        double dx = fj.X - fi.X, dy = fj.Y - fi.Y;
        double along = dx * ux + dy * uy, across = Math.Abs(-dx * uy + dy * ux);
        return along > 0 && along < (fi.Length + fj.Length) / 2 + 0.8 + stop && across < fi.Beam + fj.Beam + 0.3 ? along : -1;
    }

    /// <summary>Head-on: which of two boats holds (i yields to j): the one coming in, else the later in the list.</summary>
    private bool Yields(int i, int j)
    {
        bool iOut = _f[i].GoingOut, jOut = _f[j].GoingOut;
        if (iOut != jOut) return !iOut;
        return i > j;
    }
}
