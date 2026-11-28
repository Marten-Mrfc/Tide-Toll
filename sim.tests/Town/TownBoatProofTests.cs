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
}
