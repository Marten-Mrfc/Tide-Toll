using TideToll.Sim.Testing;
using TideToll.Sim.Town;
using Xunit.Abstractions;
using T = TideToll.Sim.Town.Town;

namespace TideToll.Sim.Tests.Town;

/// <summary>
/// n6 round 9: the boats' traffic is a rule of the simulation (TownRiverBoats.cs: one right of way for the whole river),
/// proved here tick by tick with no frame rate in it, over whole second ages on seeds 1 to 10 with two buyers, with rigid
/// hulls (rectangles on Town.HullDir): never a boat coming in below one going out (by state), the river never standing
/// still while a boat wants to move, never two moving in the landing stretch, no two hulls closer than the drawing's margin
/// each side, no hull out of the water or on the quay's face, no hull under the drawbridge's leaf unless it is fully up,
/// no villager on the span while a hull is in the passage, and the longest a boat stands waiting for the right of way.
/// </summary>
public class TownBoatTrafficTests
{
    private readonly ITestOutputHelper _out;
    public TownBoatTrafficTests(ITestOutputHelper o) { _out = o; }

    /// <summary>The longest a boat may stand waiting for the right of way (seconds): the river is held by one boat at a
    /// time, each through it in well under a minute (the river's length at BoatSpeed, the sideways moves and the leaf), and
    /// a boat waits for at most the two before it in the order. Well under the boats' patience (TownRulesRiver.WaitPatience
    /// and BoatPatience, 120 s and more).</summary>
    public const double WaitMax = 90;

    public sealed class Stats
    {
        public long Ticks, BoatTicks, Meet, TwoInStretch, Touch, Bank, UnderLeaf, WalkerWithHull;
        public double LongestWait, LongestWaitAt, LeastRoom = double.MaxValue, LeastBank = double.MaxValue;
        public int Come, MostUnderWay;
        public double Stall, LongestStall, LongestStallAt;
        public string First = "", FirstTouch = "", FirstBank = "", LongestWho = "";
        public bool BridgeWas;
    }

    /// <summary>The room each side between two hulls as drawn: rigid rectangles on their headings.</summary>
    internal static double Room(T t, TideToll.Sim.Town.BoatState a, TideToll.Sim.Town.BoatState b)
    {
        t.HullDir(a, out double aux, out double auy); t.HullDir(b, out double bux, out double buy);
        return T.RigidRoom(a.X, a.Y, aux, auy, T.BoatLen(a) / 2, T.BoatBeam(a), b.X, b.Y, bux, buy, T.BoatLen(b) / 2, T.BoatBeam(b));
    }

    /// <summary>Checks one tick of town t (in the second age), adding to s; wait[i] is boat i's standing time.</summary>
    internal static void CheckTick(T t, Stats s, double[] wait)
    {
        var r = t.R!; var rp = t.RiverPlan!;
        var bs = r.Boats;
        s.Ticks++;
        int underIn = 0, underOut = 0, inStretch = 0;
        bool draw = t.CrossingExists(RiverLinkKind.Drawbridge);
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            if (b.Phase == BoatPhase.Gone || b.Id < 0) { wait[i] = 0; continue; }
            s.BoatTicks++;
            double h = T.BoatLen(b) / 2;
            bool moved = Math.Abs(b.Y - b.PrevY) > 1e-9 || Math.Abs(b.X - b.PrevX) > 1e-9;
            if (moved && b.Phase == BoatPhase.Arriving) underIn++;
            if (moved && b.Phase == BoatPhase.Leaving) underOut++;
            if (moved && t.InStretch(b)) inStretch++;
            // standing while it wants to move (coming in or going out, not yet at its place)
            bool standing = !moved && b.Phase is BoatPhase.Arriving or BoatPhase.Leaving;
            wait[i] = standing ? wait[i] + TownRules.Dt : 0;
            if (wait[i] > s.LongestWait) { s.LongestWait = wait[i]; s.LongestWaitAt = t.Time; s.LongestWho = $"boat {i} {b.Kind} {b.Phase} berth {b.Berth} slot {b.WaitSlot} at ({b.X:0.00},{b.Y:0.00}), holder {r.ReachHolder}"; }
            t.HullDir(b, out double ux, out double uy);
            double bank = T.BankRoom(rp, b.X, b.Y, ux, uy, h, T.BoatBeam(b));
            if (b.Y - h < t.Plan.Map.Size - 1) s.LeastBank = Math.Min(s.LeastBank, bank);
            if (bank < -1e-6 && b.Y - h < t.Plan.Map.Size - 1)
            {
                s.Bank++;
                if (s.FirstBank.Length == 0) s.FirstBank = $"t {t.Time:0.0}: boat {i} ({b.Kind} {b.Phase} {b.X:0.00},{b.Y:0.00}) {bank:0.000} in a bank";
            }
            for (int j = i + 1; j < bs.Length; j++)
            {
                var o = bs[j];
                if (o.Phase == BoatPhase.Gone || o.Id < 0) continue;
                double room = Room(t, b, o);
                s.LeastRoom = Math.Min(s.LeastRoom, room);
                if (room < T.Margin - 1e-6)
                {
                    s.Touch++;
                    if (s.FirstTouch.Length == 0) s.FirstTouch = $"t {t.Time:0.0}: boats {i} ({b.Kind} {b.Phase} {b.X:0.00},{b.Y:0.00}) and {j} ({o.Kind} {o.Phase} {o.X:0.00},{o.Y:0.00}) room {room:0.000}";
                }
            }
            // (a drawbridge built over a boat goes up at once, the next tick)
            if (draw && s.BridgeWas && b.Y + h > rp.DrawRow && b.Y - h < rp.DrawRow + 1)
            {
                if (r.Lift < 1) { s.UnderLeaf++; if (s.First.Length == 0) s.First = $"t {t.Time:0.0}: boat {i} under the leaf at lift {r.Lift:0.00}"; }
                if (r.OnDraw > 0) { s.WalkerWithHull++; if (s.First.Length == 0) s.First = $"t {t.Time:0.0}: a walker on the span with boat {i} under it"; }
            }
        }
        s.BridgeWas = draw;
        // (by state: a boat coming in on the river below a boat going out on the river, lying at a place or not under way
        // as it may be, would meet it; above it they move apart)
        double inLow = double.MinValue, outHigh = double.MaxValue;
        bool wants = false;
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            if (b.Phase == BoatPhase.Gone || b.Id < 0) continue;
            bool onRiver = !t.LyingAtAPlace(b);
            if (onRiver && b.Phase == BoatPhase.Arriving) inLow = Math.Max(inLow, b.Y);
            if (onRiver && b.Phase == BoatPhase.Leaving) outHigh = Math.Min(outHigh, b.Y);
            if (b.Phase == BoatPhase.Leaving || b.Phase == BoatPhase.Arriving && !t.LyingAtAPlace(b) || b.Phase == BoatPhase.Arriving && b.Berth >= 0) wants = true;
        }
        if (inLow > outHigh) { s.Meet++; if (s.First.Length == 0) s.First = $"t {t.Time:0.0}: a boat coming in below one going out"; }
        // liveness: a stretch of time in which a boat wants to move and none moves
        s.Stall = wants && underIn + underOut == 0 ? s.Stall + TownRules.Dt : 0;
        if (s.Stall > s.LongestStall) { s.LongestStall = s.Stall; s.LongestStallAt = t.Time; }
        if (inStretch > 1) { s.TwoInStretch++; if (s.First.Length == 0) s.First = $"t {t.Time:0.0}: {inStretch} boats moving in the landing stretch"; }
        s.MostUnderWay = Math.Max(s.MostUnderWay, underIn + underOut);
    }

    internal static Stats Play(int seed, BotKind kind, int maxMinutes = 80)
    {
        var t = new T(seed);
        var bot = new TownBot(kind, seed) { PlayOn = true };
        var s = new Stats();
        var wait = new double[TownRulesRiver.MaxBoats];
        long ticks = (long)maxMinutes * 60 * TownRules.TickHz;
        for (long k = 0; k < ticks && !t.HasSeal; k++)
        {
            t.Step();
            if (t.InRiverAge && t.R!.Boats.Length > 0) CheckTick(t, s, wait);
            bot.Act(t);
        }
        s.Come = t.BoatsCome;
        return s;
    }

    public static IEnumerable<object[]> Runs()
    {
        // (seeds 1 to 10; and 19, a map whose berths work as a stack: TownHarbourTests)
        foreach (int seed in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 19 })
            foreach (var k in new[] { BotKind.Payback, BotKind.Cheapest }) yield return new object[] { seed, k };
    }

    [Theory]
    [MemberData(nameof(Runs))]
    public void BoatsTakeTurnsAndNeverTouch(int seed, BotKind kind)
    {
        var s = Play(seed, kind);
        _out.WriteLine($"seed {seed} {kind}: boats come {s.Come}, {s.BoatTicks} boat-ticks, longest wait {s.LongestWait:0.0} s at {s.LongestWaitAt:0} ({s.LongestWho}), longest stall {s.LongestStall:0.0} s, meeting {s.Meet}, two in the stretch {s.TwoInStretch}, most under way {s.MostUnderWay}, least room {s.LeastRoom:0.000} ({s.Touch} under the margin) {s.FirstTouch}, least inside the banks {s.LeastBank:0.000} ({s.Bank}) {s.FirstBank}, under the leaf {s.UnderLeaf}, walker with hull {s.WalkerWithHull}");
        Assert.True(s.BoatTicks > 1000, "boats came");
        // (was "never two boats under way" on the whole river; the lead's order of 28 November: boats going the same way may
        // follow one another; nobody meets anybody, and in the landing stretch one moves at a time. Round 9's fix: a boat
        // moving up from post 0 while one going out is below the stretch: both under way, moving apart)
        Assert.True(s.Meet == 0, $"never a boat coming in below one going out ({s.Meet}): {s.First}");
        Assert.True(s.TwoInStretch == 0, $"never two boats moving in the landing stretch ({s.TwoInStretch}): {s.First}");
        Assert.True(s.Touch == 0, $"no two rigid hulls closer than the drawing's margin each side ({s.Touch} ticks): {s.FirstTouch}");
        Assert.True(s.Bank == 0, $"no rigid hull in a bank or on the quay's face ({s.Bank} ticks): {s.FirstBank}");
        Assert.True(s.UnderLeaf == 0, $"no hull under the leaf unless it is fully up ({s.UnderLeaf}): {s.First}");
        Assert.True(s.WalkerWithHull == 0, $"no villager on the span while a hull is in the passage ({s.WalkerWithHull}): {s.First}");
        // (on a map whose berths work as a stack the upper berth's boat waits for the lower one's whole stay: its patience)
        double bound = TownRiverPlanner.Build(TownPlanner.Build(seed)).Stack ? WaitMax + TownRulesRiver.BoatPatience[1] : WaitMax;
        Assert.True(s.LongestWait <= bound, $"the longest wait for the right of way {s.LongestWait:0.0} s (bound {bound} s) at t {s.LongestWaitAt:0} ({s.LongestWho})");
        Assert.True(s.LongestStall <= bound, $"the river never stands still while a boat wants to move for more than {bound} s ({s.LongestStall:0.0} s at t {s.LongestStallAt:0})");
    }

    /// <summary>A town saved before round 5 (version 3; its boats at the old berths and waiting places) loads and plays ten
    /// minutes under the same checks, boats still coming and leaving.</summary>
    [Fact]
    public void ATownSavedBeforePlaysOn()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Town", "data", "town-v3-seed3-river6min.json");
        if (!File.Exists(path)) path = Path.Combine(FindRoot(), "sim.tests", "Town", "data", "town-v3-seed3-river6min.json");
        var t = TownSave.Load(File.ReadAllText(path));
        Assert.True(t.InRiverAge, "the kept save is in the second age");
        var bot = new TownBot(BotKind.Payback, 3) { PlayOn = true };
        var s = new Stats();
        var wait = new double[TownRulesRiver.MaxBoats];
        int come = t.BoatsCome;
        for (long k = 0; k < 10L * 60 * TownRules.TickHz; k++) { t.Step(); CheckTick(t, s, wait); bot.Act(t); }
        _out.WriteLine($"v3 save: both ways {s.Meet}, two in the stretch {s.TwoInStretch}, most under way {s.MostUnderWay}, least room {s.LeastRoom:0.000} ({s.Touch}), bank {s.Bank}, under the leaf {s.UnderLeaf}, longest wait {s.LongestWait:0.0} s, boats come {t.BoatsCome - come}");
        Assert.True(s.Meet == 0 && s.TwoInStretch == 0 && s.Touch == 0 && s.Bank == 0 && s.UnderLeaf == 0 && s.WalkerWithHull == 0, s.First + s.FirstTouch + s.FirstBank);
        Assert.True(t.BoatsCome - come >= 5, $"boats still come ({t.BoatsCome - come})");
    }

    private static string FindRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "sim.tests"))) d = d.Parent;
        return d?.FullName ?? ".";
    }

    [Fact]
    public void ThePlacesLieWhereTheyShould()
    {
        for (int seed = 1; seed <= 10; seed++)
        {
            var t = new T(seed);
            var rp = TownRiverPlanner.Build(t.Plan);
            Assert.True(rp.WaitY[0] >= rp.DrawRow + 1.8, $"seed {seed}: post 0 at {rp.WaitY[0]} below the drawbridge ({rp.DrawRow})");
            Assert.True(rp.WaitY[0] + TownRulesRiver.BoatLength[1] < t.Plan.Map.Size - 1, $"seed {seed}: post 0 on the map");
            Assert.True(rp.BerthY[1] - rp.BerthY[0] >= TownRulesRiver.BoatLength[1], $"seed {seed}: berths a barge's length apart");
        }
    }
}
