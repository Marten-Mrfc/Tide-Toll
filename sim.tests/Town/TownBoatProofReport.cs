using TideToll.Sim.Town;
using Xunit.Abstractions;
using T = TideToll.Sim.Town.Town;

namespace TideToll.Sim.Tests.Town;

/// <summary>n6 round 9: what would fit where the proof is short (reported), and asserted: on a Whole or Stack plan every place keeps the margin against every pair of
/// kinds the level lets meet there, and both kinds' line stays in the water: each place's room for every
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
                {
                    double room = T.PlaceRoom(rp, p, out _, true, 1 << a, 1 << m);
                    line += $" {(a == 0 ? "R" : "B")}{(m == 0 ? "r" : "b")} {room:0.00}";
                    bool skip = rp.Stack && p == 1;
                    if (rp.Level != RiverLevel.Solo && !skip) Assert.True(room >= T.Margin - 1e-9, $"seed {seed} ({rp.Level}): {T.PlaceName(p)} lying {(a == 0 ? "rowboat" : "barge")}, passing {(m == 0 ? "rowboat" : "barge")}: {room:0.000}");
                }
                line += ";";
            }
            double lb = T.LineBankRoom(rp, 1, rp.BerthY[0] - 5, out double at), lr = T.LineBankRoom(rp, 0, rp.BerthY[0] - 5, out double at0);
            Assert.True(lb >= 0 && lr >= 0, $"seed {seed}: the line out of the water (barge {lb:0.000} at {at:0.0}, rowboat {lr:0.000} at {at0:0.0})");
            _out.WriteLine(line + $" line in the water: barge {lb:0.00} (row {at:0.0}), rowboat {lr:0.00} (row {at0:0.0}); quay water {rp.East[(int)rp.BerthY[1]] - rp.West[(int)rp.BerthY[1]]} cells");
        }
    }
}
