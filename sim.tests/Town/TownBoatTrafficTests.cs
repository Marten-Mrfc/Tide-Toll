using TideToll.Sim.Testing;
using TideToll.Sim.Town;
using Xunit.Abstractions;
using T = TideToll.Sim.Town.Town;

namespace TideToll.Sim.Tests.Town;

/// <summary>
/// n6 round 5: the boats' traffic is a rule of the simulation (TownRiverBoats.cs), proved here tick by tick with no frame
/// rate in it: over a whole second age on seeds 1 to 5 with two buyers, never two boats under way in the landing reach,
/// no two hulls overlapping, no hull under the drawbridge's leaf unless it is fully up, no villager on the span while a
/// hull is in the passage, and the longest a boat stands waiting for its right of way.
/// </summary>
public class TownBoatTrafficTests
{
    private readonly ITestOutputHelper _out;
    public TownBoatTrafficTests(ITestOutputHelper o) { _out = o; }

    /// <summary>The longest a boat may stand still on the river waiting for its right of way (seconds): the reach is held
    /// by one boat at a time and every holder is through in well under a minute (see the progress file), so a boat waits
    /// for at most the two boats before it in the order, and the drawbridge's lift. Not the tide.</summary>
    public const double WaitMax = 45;

    public sealed class Stats
    {
        public long Ticks, BoatTicks, Overlaps, TwoUnderWay, UnderLeaf, WalkerWithHull, Lifts;
        public double LongestWait, LongestWaitAt;
        public string First = "";
        public bool BridgeWas;
        public long RigidOverlaps, Bank;
        public string FirstBank = "";
        public int BoatsCome;
        public string FirstRigid = "";
    }

    /// <summary>Round 7: two hulls overlap as drawn (rigid; Rigid below).</summary>
    internal static bool Overlap(T t, TideToll.Sim.Town.BoatState a, TideToll.Sim.Town.BoatState b) => Rigid(t, a, b);

    /// <summary>Two hulls as drawn: rigid rectangles, each turned to the heading of where it lies over its length (its lane,
    /// or the near bank), touching (no room between).</summary>
    internal static bool Rigid(T t, TideToll.Sim.Town.BoatState a, TideToll.Sim.Town.BoatState b)
    {
        Dir(t, a, out double aux, out double auy); Dir(t, b, out double bux, out double buy);
        return T.RigidOverlap(a.X, a.Y, aux, auy, T.BoatLen(a) / 2, T.BoatBeam(a), b.X, b.Y, bux, buy, T.BoatLen(b) / 2, T.BoatBeam(b), 0);
    }

    private static void Dir(T t, TideToll.Sim.Town.BoatState b, out double ux, out double uy) => t.HullDir(b, out ux, out uy);

    /// <summary>A rigid hull's corners lie in the water (the drawing's bank check: 0.02 of play; along the quay its face).</summary>
    internal static bool InWater(TideToll.Sim.Town.RiverPlan rp, double x, double y, double ux, double uy, double h, double w)
    {
        double qc = (rp.BerthY[0] + rp.BerthY[1]) / 2;
        for (int c = 0; c < 4; c++)
        {
            double sa = c < 2 ? h : -h, sb = c % 2 == 0 ? w : -w;
            double cx = x + ux * sa - uy * sb, cy = y + uy * sa + ux * sb;
            bool quay = cy > qc - 4.5 && cy < qc + 4.5;
            if (cx < T.At(rp.WestX, cy) + (quay ? 0.35 : 0) - 0.02 || cx > T.At(rp.EastX, cy) + 0.02) return false;
        }
        return true;
    }

    /// <summary>Checks one tick of town t (in the second age), adding to s; wait[i] is boat i's standing time.</summary>
    internal static void CheckTick(T t, Stats s, double[] wait)
    {
        var r = t.R!; var rp = t.RiverPlan!;
        var bs = r.Boats;
        s.Ticks++;
        int underway = 0;
        bool draw = t.CrossingExists(RiverLinkKind.Drawbridge);
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            if (b.Phase == BoatPhase.Gone || b.Id < 0) { wait[i] = 0; continue; }
            s.BoatTicks++;
            double h = T.BoatLen(b) / 2;
            bool moved = Math.Abs(b.Y - b.PrevY) > 1e-9 || Math.Abs(b.X - b.PrevX) > 1e-9;
            if (moved) underway++;
            if (b.Y < t.Plan.Map.Size - h - 0.5)
            {
                t.HullDir(b, out double bux, out double buy);
                if (!InWater(rp, b.X, b.Y, bux, buy, h, T.BoatBeam(b))) { s.Bank++; if (s.FirstBank.Length == 0) s.FirstBank = $"t {t.Time:0.0}: boat {i} ({b.Kind} {b.Phase} {b.X:0.00},{b.Y:0.00})"; }
            }
            // standing while it wants to move (coming in or going out, not yet at its place)
            bool standing = !moved && b.Phase is BoatPhase.Arriving or BoatPhase.Leaving;
            wait[i] = standing ? wait[i] + TownRules.Dt : 0;
            if (wait[i] > s.LongestWait) { s.LongestWait = wait[i]; s.LongestWaitAt = t.Time; }
            for (int j = i + 1; j < bs.Length; j++)
            {
                var o = bs[j];
                if (o.Phase == BoatPhase.Gone || o.Id < 0) continue;
                if (Rigid(t, b, o))
                {
                    s.RigidOverlaps++;
                    if (s.FirstRigid.Length == 0) s.FirstRigid = $"t {t.Time:0.0}: boats {i} ({b.Kind} {b.Phase} {b.X:0.00},{b.Y:0.00} v {b.Speed:0.00} line {T.LineAt(rp, b.Y, T.BoatBeam(b)):0.00} berth {b.Berth} slot {b.WaitSlot}) and {j} ({o.Kind} {o.Phase} {o.X:0.00},{o.Y:0.00} v {o.Speed:0.00} line {T.LineAt(rp, o.Y, T.BoatBeam(o)):0.00} berth {o.Berth} slot {o.WaitSlot}), holder {r.ReachHolder}, draw {rp.DrawRow}, posts {rp.WaitY[0]:0.0}/{rp.WaitY[1]:0.0}/{rp.WaitY[2]:0.0}, berths {rp.BerthY[0]:0.0}/{rp.BerthY[1]:0.0}, lie {rp.LieTop:0.0}..{rp.LieBottom:0.0}";
                }
                if (!Overlap(t, b, o)) continue;
                s.Overlaps++;
                if (s.First.Length == 0) s.First = $"t {t.Time:0.0}: boats {i} ({b.Phase} {b.X:0.00},{b.Y:0.00}) and {j} ({o.Phase} {o.X:0.00},{o.Y:0.00})";
            }
            // (a drawbridge built over a boat goes up at once, the next tick)
            if (draw && s.BridgeWas && b.Y + h > rp.DrawRow && b.Y - h < rp.DrawRow + 1)
            {
                if (r.Lift < 1) { s.UnderLeaf++; if (s.First.Length == 0) s.First = $"t {t.Time:0.0}: boat {i} under the leaf at lift {r.Lift:0.00}"; }
                if (r.OnDraw > 0) { s.WalkerWithHull++; if (s.First.Length == 0) s.First = $"t {t.Time:0.0}: a walker on the span with boat {i} under it"; }
            }
        }
        s.BridgeWas = draw;
        s.BoatsCome = t.BoatsCome;
        if (underway > 1) { s.TwoUnderWay++; if (s.First.Length == 0) s.First = $"t {t.Time:0.0}: {underway} boats under way in the reach"; }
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
        return s;
    }

    public static IEnumerable<object[]> Runs()
    {
        for (int seed = 1; seed <= 10; seed++)
            foreach (var k in new[] { BotKind.Payback, BotKind.Cheapest }) yield return new object[] { seed, k };
    }

    [Theory]
    [MemberData(nameof(Runs))]
    public void BoatsTakeTurnsAndNeverOverlap(int seed, BotKind kind)
    {
        var s = Play(seed, kind);
        _out.WriteLine($"seed {seed} {kind}: {s.BoatTicks} boat-ticks, longest wait {s.LongestWait:0.0} s at {s.LongestWaitAt:0}, overlaps {s.Overlaps}, two under way {s.TwoUnderWay}, under the leaf {s.UnderLeaf}, walker with hull {s.WalkerWithHull}, rigid {s.RigidOverlaps} {s.FirstRigid}, bank {s.Bank} {s.FirstBank}, boats come {s.BoatsCome}");
        Assert.True(s.BoatTicks > 1000, "boats came");
        Assert.True(s.TwoUnderWay == 0, $"never two boats under way on the river ({s.TwoUnderWay}): {s.First}");
        Assert.True(s.Overlaps == 0, $"no two hulls overlap ({s.Overlaps}): {s.First}");
        Assert.True(s.UnderLeaf == 0, $"no hull under the leaf unless it is fully up ({s.UnderLeaf}): {s.First}");
        Assert.True(s.WalkerWithHull == 0, $"no villager on the span while a hull is in the passage ({s.WalkerWithHull}): {s.First}");
        Assert.True(s.LongestWait <= WaitMax, $"the longest wait for a right of way {s.LongestWait:0.0} s (bound {WaitMax} s) at t {s.LongestWaitAt:0}");
    }

    /// <summary>A town saved before round 5 (its boats at the old berths and waiting places) loads and plays ten minutes
    /// with no two hulls ever overlapping, nobody under a lowered leaf, and boats still coming and leaving.</summary>
    [Fact]
    public void ATownSavedBeforePlaysOnWithoutOverlaps()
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
        _out.WriteLine($"v3 save: overlaps {s.Overlaps}, two under way {s.TwoUnderWay}, under the leaf {s.UnderLeaf}, longest wait {s.LongestWait:0.0} s, boats come {t.BoatsCome - come}");
        Assert.True(s.Overlaps == 0 && s.TwoUnderWay == 0 && s.UnderLeaf == 0 && s.WalkerWithHull == 0, s.First);
        Assert.True(t.BoatsCome - come >= 5, $"boats still come ({t.BoatsCome - come})");
    }

    private static string FindRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "sim.tests"))) d = d.Parent;
        return d?.FullName ?? ".";
    }

    /// <summary>n6 round 6: the hulls as drawn (rigid, turned to their lanes or the bank) never touch either, over the same
    /// runs: the gate and the posts lie where two rigid barges pass a beam's room apart.</summary>
    [Theory]
    [MemberData(nameof(Runs))]
    public void RigidHullsNeverTouch(int seed, BotKind kind)
    {
        var s = Play(seed, kind);
        _out.WriteLine($"seed {seed} {kind}: rigid {s.RigidOverlaps} {s.FirstRigid}; bank {s.Bank} {s.FirstBank}");
        Assert.True(s.RigidOverlaps == 0, $"no two rigid hulls (as drawn) touch ({s.RigidOverlaps} ticks): {s.FirstRigid}");
        Assert.True(s.Bank == 0, $"no rigid hull touches a bank ({s.Bank} ticks): {s.FirstBank}");
    }

    [Fact]
    public void ThePlacesAndTheLineArePassableAndInTheWater()
    {
        for (int seed = 1; seed <= 10; seed++)
        {
            var t = new T(seed);
            var rp = TownRiverPlanner.Build(t.Plan);
            Assert.True(rp.WaitY[0] >= rp.DrawRow + 1.8, $"seed {seed}: post 0 at {rp.WaitY[0]} below the drawbridge ({rp.DrawRow})");
            for (int k = 1; k < Math.Min(rp.WaitY.Length, TownRulesRiver.MaxBoats - 1); k++)
                Assert.True(rp.WaitY[k] >= rp.WaitY[k - 1] + TownRulesRiver.BoatLength[1] + 0.6 - 1e-9, $"seed {seed}: post {k} a barge's length below the one above");
            Assert.True(rp.BerthY[1] - rp.BerthY[0] >= TownRulesRiver.BoatLength[1], $"seed {seed}: berths a barge's length apart");
            // Round 7's proof: a boat of either kind lying at any berth or post a boat can need keeps the drawing's margin
            // (0.1 each side) from a mover of either kind on its line, both rigid; and the mover clears both banks all
            // the way along the river.
            for (int k = 0; k < 2; k++) Assert.True(T.PlaceRoom(rp, k, -1) >= 0.1 - 1e-9, $"seed {seed}: berth {k} passable ({T.PlaceRoom(rp, k, -1):0.00})");
            for (int k = 0; k < TownRulesRiver.MaxBoats - 1; k++) Assert.True(T.PlaceRoom(rp, -1, k) >= 0.1 - 1e-9, $"seed {seed}: post {k} passable ({T.PlaceRoom(rp, -1, k):0.00})");
            for (int m = 0; m < 2; m++)
            {
                double len = TownRulesRiver.BoatLength[m], bm = TownRulesRiver.BoatHalfBeam[m];
                for (double y = len; y < t.Plan.Map.Size - len; y += 0.25)
                {
                    T.LineDir(rp, y, len, bm, out double ux, out double uy);
                    Assert.True(InWater(rp, T.LineAt(rp, y, bm), y, ux, uy, len / 2, bm), $"seed {seed}: the mover's line ({(m == 0 ? "rowboat" : "barge")}) in the water at row {y:0.00}");
                }
            }
        }
    }
}
