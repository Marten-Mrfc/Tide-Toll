using TideToll.Sim.Town;
using Xunit.Abstractions;
using T = TideToll.Sim.Town.Town;

namespace TideToll.Sim.Tests.Town;

/// <summary>
/// n6 round 9: the static proof of the boats' rule (nobody passes anybody under way): on every seed's map, with rigid
/// hulls (rectangles) and the drawing's margin (Town.Margin each side), a mover of either kind on the line clears a boat
/// of either kind lying at every berth, post and the gate, and both banks, on every row it sails; and moving sideways to
/// or from any place it clears the boats lying at the others and the banks (Town.Proof).
/// </summary>
public class TownBoatProofTests
{
    private readonly ITestOutputHelper _out;
    public TownBoatProofTests(ITestOutputHelper o) { _out = o; }

    internal static RiverPlan PlanOf(int seed) => TownRiverPlanner.Build(TownPlanner.Build(seed));

    [Fact]
    public void ThePlacesAndTheLineArePassableAndInTheWater()
    {
        var bad = new List<string>();
        for (int seed = 1; seed <= 10; seed++)
        {
            var rp = PlanOf(seed);
            double room = T.Proof(rp, out string where);
            string line = $"seed {seed}: smallest room {room:0.000} ({where}); ";
            foreach (int p in T.Places(rp)) line += $"{T.PlaceName(p)} {T.PlaceRoom(rp, p, out _):0.00} ";
            line += $"post 0 row {rp.WaitY[0]:0.0}, drawbridge {rp.DrawRow}, pool {rp.PoolQuay} cells at the quay, {rp.PoolPost} at the post{(rp.Stack ? ", stack" : "")}";
            _out.WriteLine(line);
            if (room < T.Margin - 1e-9) bad.Add(line);
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    /// <summary>The same proof on seeds 1 to 100: how many pass (reported; the plan's own tests run 100 maps).</summary>
    [Fact]
    public void TheProofOnAHundredMaps()
    {
        int pass = 0; var fails = new List<string>(); var stacks = new List<int>();
        for (int seed = 1; seed <= 100; seed++)
        {
            var rp = PlanOf(seed);
            double room = T.Proof(rp, out string where);
            if (room >= T.Margin - 1e-9) pass++; else fails.Add($"seed {seed}: {room:0.000} ({where})");
            if (rp.Stack) stacks.Add(seed);
        }
        _out.WriteLine($"proof passes on {pass} of 100 maps; the berths work as a stack on {stacks.Count}: {string.Join(", ", stacks)}");
        foreach (var f in fails) _out.WriteLine(f);
        Assert.True(pass == 100, $"proof passes on {pass} of 100 maps:\n" + string.Join("\n", fails));
    }
    /// <summary>n6 round 9 (the crossing wait): no place where a boat lies still covers a crossing. On seeds 1 to 100, a
    /// boat of either kind at either berth, at post 0, or waiting on the line with its bow at the landing stretch's lower
    /// end lies on no crossing's row (the ford, the ferry's line, the footbridge: the row and 0.3 above, 0.3 below) nor in
    /// the drawbridge's passage; and where it lies below the drawbridge bound up through it (post 0, the stretch's end)
    /// its bow is at least TownRulesRiver.DrawApproach rows below the passage, so a boat lying there for its turn does
    /// not keep villagers off the bridge (TownRiverBoats.BoatNearDraw).</summary>
    [Fact]
    public void NoBoatLyingStillHoldsACrossing()
    {
        var bad = new List<string>();
        for (int seed = 1; seed <= 100; seed++)
        {
            var rp = PlanOf(seed);
            double passTop = rp.DrawRow - 0.8, passBottom = rp.DrawRow + 1.8;
            double stretchBottom = rp.StretchEnd;
            for (int k = 0; k < 2; k++)
            {
                double len = TownRulesRiver.BoatLength[k];
                var spots = new List<(string, double)>();
                foreach (int p in T.Places(rp)) { T.PlacePose(rp, p, k, out _, out double y, out _, out _); spots.Add((T.PlaceName(p), y)); }
                spots.Add(("the stretch's lower end", stretchBottom + len / 2));
                foreach (var (name, y) in spots)
                {
                    double top = y - len / 2, bottom = y + len / 2;
                    foreach (int row in new[] { rp.FordRow, rp.FerryRow, rp.FootRow })
                        if (row + 1.3 > top && row - 0.3 < bottom) bad.Add($"seed {seed}: a {(k == 0 ? "rowboat" : "barge")} at {name} ({top:0.0}..{bottom:0.0}) on the crossing row {row}");
                    if (passBottom > top && passTop < bottom) bad.Add($"seed {seed}: a {(k == 0 ? "rowboat" : "barge")} at {name} in the drawbridge's passage");
                    if (top >= passBottom && top - passBottom < TownRulesRiver.DrawApproach)
                        bad.Add($"seed {seed}: a {(k == 0 ? "rowboat" : "barge")} at {name}: its bow {top - passBottom:0.00} rows below the drawbridge's passage (keeps villagers off)");
                }
            }
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)) + $" ({bad.Count})");
    }
    /// <summary>n6 round 9: every plan carries a level (Whole, Stack, Solo; TownRiverHarbour.Lay) whose own proof passes,
    /// and post 0 leaves a barge's length of river below it to the map's edge (a boat coming in never lies on one
    /// lying there). Seeds 1 to 200; Gate: 1 to 5000.</summary>
    [Fact]
    public void EveryPlanHasALevelWhoseProofPasses() => Levels(1, 200);

    [Fact]
    [Trait("Category", "Gate")]
    public void EveryPlanHasALevelWhoseProofPassesOnFiveThousandMaps() => Levels(1, 5000);

    private void Levels(int a, int b)
    {
        var count = new int[3]; var bad = new List<string>();
        for (int seed = a; seed <= b; seed++)
        {
            var rp = PlanOf(seed);
            count[(int)rp.Level]++;
            double room = T.ProofOfLevel(rp, out string where);
            if (room < T.Margin - 1e-9) bad.Add($"seed {seed} ({rp.Level}): {room:0.000} {where}");
            int n = rp.West.Length;
            if (rp.WaitY[0] + 2 * TownRulesRiver.BoatLength[1] > n) bad.Add($"seed {seed}: post 0 at {rp.WaitY[0]:0.0} leaves less than a barge's length to the edge");
        }
        _out.WriteLine($"seeds {a} to {b}: whole {count[0]}, stack {count[1]}, solo {count[2]}");
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)) + $" ({bad.Count})");
    }

    /// <summary>A new town's seed (TownRiverPlanner.DrawWholeSeed, as Main.NewTown draws it) is always a Whole map: three
    /// hundred draws from a fixed random source.</summary>
    [Fact]
    public void ANewTownIsAlwaysWhole()
    {
        var rng = new Random(20261128);
        int redrawn = 0, last = 0;
        for (int k = 0; k < 300; k++)
        {
            int tries = 0;
            int seed = TownRiverPlanner.DrawWholeSeed(() => { tries++; return rng.Next(1, int.MaxValue); }, last);
            redrawn += tries - 1;
            Assert.Equal(RiverLevel.Whole, PlanOf(seed).Level);
            Assert.NotEqual(last, seed);
            last = seed;
        }
        _out.WriteLine($"300 new towns, {redrawn} seeds drawn again");
    }

    /// <summary>The river plan (with the harbour's search) is built on every town and every load: its time, bounded.</summary>
    [Fact]
    public void ARiverPlanIsBuiltQuickly()
    {
        var plans = new List<TownPlan>();
        for (int seed = 1; seed <= 20; seed++) plans.Add(TownPlanner.Build(seed));
        TownRiverPlanner.Build(plans[0]);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        foreach (var tp in plans) TownRiverPlanner.Build(tp);
        double ms = sw.Elapsed.TotalMilliseconds / plans.Count;
        _out.WriteLine($"river plan: {ms:0} ms a map (20 maps)");
        Assert.True(ms < 400, $"a river plan takes {ms:0} ms (bound 400)");
    }
    /// <summary>n6 round 9 (the code review): what the proof does not model, checked here on seeds 1 to 200: two boats lying
    /// at two places never come within the margin (either kind each); a boat waiting on the line with its bow at the
    /// landing stretch's lower end and a boat moving sideways at post 0 (the holder) keep the margin; and the proof's
    /// tenth-of-a-row sampling against the line: the line's hull, sampled every hundredth of a row, stays in the water.</summary>
    [Fact]
    public void WhatTheProofDoesNotModelHoldsToo()
    {
        var bad = new List<string>();
        for (int seed = 1; seed <= 200; seed++)
        {
            var rp = PlanOf(seed);
            var places = T.Places(rp);
            for (int i = 0; i < places.Length; i++)
                for (int j = i + 1; j < places.Length; j++)
                    for (int a = 0; a < 2; a++) for (int c = 0; c < 2; c++)
                    {
                        T.PlacePose(rp, places[i], a, out double x1, out double y1, out double u1, out double v1);
                        T.PlacePose(rp, places[j], c, out double x2, out double y2, out double u2, out double v2);
                        double r = T.RigidRoom(x1, y1, u1, v1, TownRulesRiver.BoatLength[a] / 2, TownRulesRiver.BoatHalfBeam[a], x2, y2, u2, v2, TownRulesRiver.BoatLength[c] / 2, TownRulesRiver.BoatHalfBeam[c]);
                        if (r < T.Margin - 1e-9) bad.Add($"seed {seed}: lying at {T.PlaceName(places[i])} and {T.PlaceName(places[j])}: {r:0.000}");
                    }
            for (int a = 0; a < 2; a++) for (int c = 0; c < 2; c++)
            {
                double wy = rp.StretchEnd + TownRulesRiver.BoatLength[a] / 2;
                T.LineDir(rp, a, wy, out double wu, out double wv);
                double wx = T.LineAt(rp, a, wy);
                for (double f = 0; f <= 1.0001; f += 0.1)
                {
                    T.SidePose(rp, T.PlacePost0, c, f, out double sx, out double sy, out double su, out double sv);
                    double r = T.RigidRoom(wx, wy, wu, wv, TownRulesRiver.BoatLength[a] / 2, TownRulesRiver.BoatHalfBeam[a], sx, sy, su, sv, TownRulesRiver.BoatLength[c] / 2, TownRulesRiver.BoatHalfBeam[c]);
                    if (r < T.Margin - 1e-9) { bad.Add($"seed {seed}: waiting at the stretch's end and moving sideways at post 0: {r:0.000}"); break; }
                }
            }
            for (int k = 0; k < 2; k++)
                for (double y = rp.BerthY[0] - TownRulesRiver.BoatLength[1] / 2 - 3; y < rp.West.Length - 1; y += 0.01)
                {
                    T.LineDir(rp, k, y, out double ux, out double uy);
                    double r = T.BankRoom(rp, T.LineAt(rp, k, y), y, ux, uy, TownRulesRiver.BoatLength[k] / 2, TownRulesRiver.BoatHalfBeam[k]);
                    if (r < 0) { bad.Add($"seed {seed}: the line's {(k == 0 ? "rowboat" : "barge")} {r:0.000} in a bank at row {y:0.00}"); break; }
                }
        }
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(20)) + $" ({bad.Count})");
    }
}
