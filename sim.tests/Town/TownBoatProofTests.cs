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
}
