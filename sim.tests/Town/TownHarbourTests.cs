using TideToll.Sim.Town;
using Xunit.Abstractions;
using T = TideToll.Sim.Town.Town;

namespace TideToll.Sim.Tests.Town;

/// <summary>
/// n6 round 9: the harbour pool (TownRiverHarbour) on seeds 1 to 100: it is a function of the seed (built twice, the same),
/// it lies only on the far bank beside the quay and post 0, at most PoolMax cells past the map's water in a row, and no
/// pool cell holds anything a town or a save can hold: a plot or building of either age, a road's or a river lane's curve,
/// a river point, a crossing's row (or the row each side), a natural ford cell, or a touch (TownTouchPlanner). On maps where the
/// pool could not make the lower berth passable (the berths work as a stack), what is in the way is reported.
/// </summary>
public class TownHarbourTests
{
    private readonly ITestOutputHelper _out;
    public TownHarbourTests(ITestOutputHelper o) { _out = o; }

    private static string What(RiverPlan rp, TownPlan tp, int x, int y)
    {
        int n = tp.Map.Size;
        bool InRect(int px, int py, int w, int h) => x >= px && x < px + w && y >= py && y < py + h;
        bool Near(double[] px, double[] py) { for (int i = 0; i < px.Length; i++) if (Math.Abs(px[i] - x - 0.5) < 1.25 && Math.Abs(py[i] - y - 0.5) < 1.25) return true; return false; }
        foreach (int row in new[] { rp.DrawRow, rp.FootRow, rp.FerryRow, rp.FordRow }) if (Math.Abs(y - row) <= 1) return $"a crossing's row ({row})";
        foreach (var p in rp.Plots) if (InRect(p.X, p.Y, p.W, p.H)) return $"the river plot {p.Kind}";
        foreach (var p in tp.Plots) if (InRect(p.X, p.Y, p.W, p.H)) return $"the plot {p.Kind}";
        if (tp.Map.Footprint[y * n + x] != 0) return "a building";
        foreach (var l in rp.Links) if (Near(l.Px, l.Py)) return $"a river {l.Kind.ToString().ToLowerInvariant()} ({rp.PointName(l.A)} to {rp.PointName(l.B)})";
        foreach (var r in tp.Roads) if (Near(r.Px, r.Py)) return "a road";
        return "a river point";
    }

    [Fact]
    public void ThePoolTakesNothingASaveCanHold()
    {
        int stacks = 0, cells = 0, most = 0;
        for (int seed = 1; seed <= 100; seed++)
        {
            var tp = TownPlanner.Build(seed);
            var rp = TownRiverPlanner.Build(tp);
            var again = TownRiverPlanner.Build(TownPlanner.Build(seed));
            Assert.True(rp.Pool.AsSpan().SequenceEqual(again.Pool), $"seed {seed}: the pool is the same on every build");
            int n = tp.Map.Size;
            var touches = TownTouchPlanner.Build(tp);
            var map = tp.Map;
            for (int y = 0; y < n; y++)
            {
                int past = 0;
                for (int x = 0; x < n; x++)
                {
                    int c = y * n + x;
                    if (rp.Pool[c] == 0) continue;
                    cells++; past++;
                    string at = $"seed {seed}: pool cell ({x},{y})";
                    Assert.True(map.Water[c] == 0 && x >= T.EastOf(map, y), $"{at} on the far bank, on land");
                    Assert.True(map.Footprint[c] == 0 && map.Ford[c] == 0, $"{at} holds a building or a ford");
                    foreach (var p in tp.Plots) Assert.False(x >= p.X && x < p.X + p.W && y >= p.Y && y < p.Y + p.H, $"{at} in a first-age plot");
                    foreach (var p in rp.Plots) Assert.False(x >= p.X && x < p.X + p.W && y >= p.Y && y < p.Y + p.H, $"{at} in a river plot");
                    foreach (var r in tp.Roads) for (int i = 0; i < r.Px.Length; i++) Assert.False((int)Math.Floor(r.Px[i]) == x && (int)Math.Floor(r.Py[i]) == y, $"{at} on a road");
                    foreach (var l in rp.Links) for (int i = 0; i < l.Px.Length; i++) Assert.False((int)Math.Floor(l.Px[i]) == x && (int)Math.Floor(l.Py[i]) == y, $"{at} on a river lane");
                    foreach (int row in new[] { rp.DrawRow, rp.FootRow, rp.FerryRow, rp.FordRow }) Assert.True(Math.Abs(y - row) > 1, $"{at} by a crossing's row");
                    foreach (var s in touches) Assert.False(s.CellX == x && s.CellY == y, $"{at} holds a touch");
                    bool byQuay = y >= rp.BerthY[0] - 6 && y <= rp.BerthY[1] + 6, byPost = y >= rp.WaitY[0] - 4 && y <= rp.WaitY[0] + TownRulesRiver.BoatLength[1] + 5;
                    Assert.True(byQuay || byPost, $"{at} beside the quay or post 0");
                }
                Assert.True(past <= TownRiverHarbour.PoolMax, $"seed {seed} row {y}: {past} pool cells");
                most = Math.Max(most, past);
            }
            if (!rp.Stack) continue;
            stacks++;
            // what is in the way: each row of the quay's stretch where the far bank could not move out PoolMax cells
            var taken = TownRiverHarbour.Taken(rp, tp);
            var why = new List<string>();
            for (int y = (int)Math.Floor(rp.BerthY[0] - 2.5); y <= (int)Math.Ceiling(rp.BerthY[1] + 2.5); y++)
            {
                int e = T.EastOf(map, y);
                for (int x = e; x < e + TownRiverHarbour.PoolMax; x++)
                    if (taken[y * n + x]) { why.Add($"row {y}: {What(rp, tp, x, y)} at x {x}"); break; }
            }
            _out.WriteLine($"seed {seed}: the berths work as a stack (lower berth room {T.PlaceRoom(rp, 1, out string w):0.00}: {w}); pool {rp.PoolQuay} cells at the quay; in the way: {string.Join("; ", why)}");
        }
        _out.WriteLine($"pool cells over 100 maps {cells}, at most {most} a row; the berths work as a stack on {stacks} maps");
    }
    /// <summary>n6 round 9 (the code review): no villager ever walks or stands on a pool cell. Seeds 1 to 10 that carve a
    /// pool, played by the payback bot into the second age and twenty minutes on: every villager's cell, every tick.</summary>
    [Fact]
    public void NoVillagerWalksOrStandsOnThePool()
    {
        int maps = 0; long looks = 0;
        for (int seed = 1; seed <= 10; seed++)
        {
            var t = new T(seed);
            var bot = new TownBot(BotKind.Payback, seed) { PlayOn = true };
            while (!t.InRiverAge) { t.Step(); bot.Act(t); }
            var rp = t.RiverPlan!; int n = rp.West.Length;
            bool any = false;
            foreach (var c in rp.Pool) if (c != 0) any = true;
            if (!any) continue;
            maps++;
            double end = t.Time + 20 * 60;
            while (t.Time < end)
            {
                t.Step(); bot.Act(t);
                foreach (var v in t.S.Villagers)
                {
                    int x = (int)Math.Floor(v.X), y = (int)Math.Floor(v.Y);
                    if (x < 0 || y < 0 || x >= n || y >= n) continue;
                    looks++;
                    Assert.True(rp.Pool[y * n + x] == 0, $"seed {seed}: villager {v.Id} ({v.Phase}) at {v.X:0.00},{v.Y:0.00} on a pool cell at {t.Time:0} s");
                }
            }
        }
        _out.WriteLine($"{maps} maps with a pool, {looks} villager cells looked at");
        Assert.True(maps >= 3, $"only {maps} of seeds 1 to 10 carve a pool");
    }
}
