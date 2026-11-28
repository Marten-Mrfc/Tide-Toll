using TideToll.Sim.Town;
using Xunit.Abstractions;
using T = TideToll.Sim.Town.Town;

namespace TideToll.Sim.Tests.Town;

/// <summary>n6 round 9: what would fit where the proof is short (reported, not asserted): each place's room for every
/// pair of kinds (lying / passing).</summary>
public class TownBoatProofReport
{
    private readonly ITestOutputHelper _out;
    public TownBoatProofReport(ITestOutputHelper o) { _out = o; }

    [Fact]
    public void WhatFitsWhere()
    {
        for (int seed = 1; seed <= 10; seed++)
        {
            var rp = TownBoatProofTests.PlanOf(seed);
            string line = $"seed {seed}:";
            foreach (int p in T.Places(rp))
            {
                line += $" {T.PlaceName(p)}";
                for (int a = 0; a < 2; a++) for (int m = 0; m < 2; m++)
                    line += $" {(a == 0 ? "R" : "B")}{(m == 0 ? "r" : "b")} {T.PlaceRoom(rp, p, out _, true, 1 << a, 1 << m):0.00}";
                line += ";";
            }
            double lb = T.LineBankRoom(rp, 1, rp.BerthY[0] - 5, out double at), lr = T.LineBankRoom(rp, 0, rp.BerthY[0] - 5, out double at0);
            _out.WriteLine(line + $" line in the water: barge {lb:0.00} (row {at:0.0}), rowboat {lr:0.00} (row {at0:0.0}); quay water {rp.East[(int)rp.BerthY[1]] - rp.West[(int)rp.BerthY[1]]} cells");
        }
    }
}
