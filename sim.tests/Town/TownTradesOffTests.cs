using TideToll.Sim.Town;
using T = TideToll.Sim.Town.Town;

namespace TideToll.Sim.Tests.Town;

/// <summary>
/// n6 round 9 (the code review): "trades off changes nothing", proved tick for tick against itself rather than by a
/// recorded hash (TownTradesPinTests also moves whenever the boats' play changes). Two towns of one seed play side by
/// side with the town's filling off: in one nobody ever holds a trade (every villager's trade is put back to None, a
/// Helper, before each tick: the town before trades); the other is left alone. Every tick they must agree on the coin,
/// renown, level, purchases, every villager's job, phase and position and every boat's phase and position, from the
/// first tick through the ring and eight minutes of the second age; and the one left alone never gives anyone a trade.
/// </summary>
public class TownTradesOffTests
{
    [Theory]
    [InlineData(1, BotKind.Payback)]
    [InlineData(2, BotKind.Cheapest)]
    public void WithTradesOffNothingDiffersTickForTick(int seed, BotKind kind)
    {
        var a = new T(seed); var b = new T(seed);
        a.SetTownFillsTrades(false); b.SetTownFillsTrades(false);
        var botA = new TownBot(kind, seed) { PlayOn = true };
        var botB = new TownBot(kind, seed) { PlayOn = true };
        long limit = 60L * 60 * TownRules.TickHz, ringAt = -1;
        for (long k = 0; k < limit; k++)
        {
            foreach (var v in b.S.Villagers) v.Trade = Trade.None;
            a.Step(); botA.Act(a);
            b.Step(); botB.Act(b);
            if (ringAt < 0 && a.InRiverAge) { ringAt = k; limit = k + 8L * 60 * TownRules.TickHz; }
            Assert.True(a.Coin == b.Coin && a.S.Renown == b.S.Renown && a.Level == b.Level && a.S.Purchases == b.S.Purchases,
                $"seed {seed}: the towns part at tick {k} (coin {a.Coin} / {b.Coin})");
            Assert.Equal(a.VillagerCount, b.VillagerCount);
            for (int i = 0; i < a.VillagerCount; i++)
            {
                var va = a.S.Villagers[i]; var vb = b.S.Villagers[i];
                Assert.True(va.Trade == Trade.None, $"seed {seed}: villager {i} given the trade {va.Trade} at tick {k} with trades off");
                Assert.True(va.Job == vb.Job && va.Phase == vb.Phase && va.X == vb.X && va.Y == vb.Y,
                    $"seed {seed}: villager {i} parts at tick {k}");
            }
            Assert.Equal(a.InRiverAge, b.InRiverAge);
            if (a.R == null) continue;
            for (int i = 0; i < a.R.Boats.Length; i++)
            {
                var ba = a.R.Boats[i]; var bb = b.R!.Boats[i];
                Assert.True(ba.Phase == bb.Phase && ba.X == bb.X && ba.Y == bb.Y, $"seed {seed}: boat slot {i} parts at tick {k}");
            }
        }
        Assert.True(ringAt >= 0, $"seed {seed}: the bot never rang the second age in");
    }
}
