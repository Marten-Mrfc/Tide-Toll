using TideToll.Sim.Town;
using Xunit.Abstractions;
using T = TideToll.Sim.Town.Town;

namespace TideToll.Sim.Tests.Town;

/// <summary>
/// n6 round 9: no more than TownRulesRiver.SameGoodRun (two) boats in a row ask for the same good (TownRiver.SpawnBoat);
/// the last two goods are saved with the river's state, and old saves load with none.
/// </summary>
public class TownBoatGoodsTests
{
    private readonly ITestOutputHelper _out;
    public TownBoatGoodsTests(ITestOutputHelper o) { _out = o; }

    private static string FindRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !Directory.Exists(Path.Combine(d.FullName, "sim.tests"))) d = d.Parent;
        return d?.FullName ?? ".";
    }

    /// <summary>Every boat's good, in the order they came (by boat number), over a whole second age.</summary>
    private static List<Good> Goods(T t, BotKind kind, int seed, int maxMinutes = 90)
    {
        var bot = new TownBot(kind, seed) { PlayOn = true };
        var goods = new SortedDictionary<int, Good>();
        for (long k = 0; k < (long)maxMinutes * 60 * TownRules.TickHz && !t.HasSeal; k++)
        {
            t.Step(); bot.Act(t);
            for (int i = 0; i < t.BoatCount; i++) { var b = t.Boat(i); if (b.Id >= 0 && b.Phase != BoatPhase.Gone) goods[b.Id] = b.Good; }
        }
        return goods.Values.ToList();
    }

    private static int LongestRun(List<Good> g)
    {
        int best = 0, cur = 0;
        for (int i = 0; i < g.Count; i++) { cur = i > 0 && g[i] == g[i - 1] ? cur + 1 : 1; best = Math.Max(best, cur); }
        return best;
    }

    /// <summary>Ten whole second ages in the fast set; the hundred are the Gate's.</summary>
    [Fact]
    public void NeverThreeBoatsInARowForOneGood() => NoLongRuns(10);

    [Fact]
    [Trait("Category", "Gate")]
    public void NeverThreeBoatsInARowForOneGoodInAHundredAges() => NoLongRuns(100);

    private void NoLongRuns(int ages)
    {
        int boats = 0, worst = 0;
        for (int seed = 1; seed <= ages; seed++)
        {
            var g = Goods(new T(seed), BotKind.Payback, seed);
            boats += g.Count;
            int run = LongestRun(g);
            worst = Math.Max(worst, run);
            Assert.True(run <= TownRulesRiver.SameGoodRun, $"seed {seed}: {run} boats in a row for one good ({string.Join(",", g)})");
        }
        Assert.True(boats >= ages * 5, $"{ages} ages brought only {boats} boats");
        _out.WriteLine($"{ages} whole second ages (payback bot), {boats} boats, longest run of one good {worst}");
    }

    [Fact]
    public void TheLastGoodsGoThroughASave()
    {
        var t = new T(3);
        var bot = new TownBot(BotKind.Payback, 3) { PlayOn = true };
        while (!(t.InRiverAge && t.BoatsCome >= 6)) { t.Step(); bot.Act(t); }
        var back = TownSave.Load(TownSave.Save(t));
        Assert.Equal(t.R!.LastGood0, back.R!.LastGood0);
        Assert.Equal(t.R!.LastGood1, back.R!.LastGood1);
        Assert.NotEqual(Good.None, back.R!.LastGood0);
        // and the two play on alike
        var bot2 = new TownBot(BotKind.Payback, 3) { PlayOn = true };
        for (int k = 0; k < 3000; k++) { t.Step(); bot.Act(t); back.Step(); bot2.Act(back); }
        Assert.Equal(TownSave.Save(t), TownSave.Save(back));
    }

    [Fact]
    public void KeptSavesLoadWithNoneAndPlayOn()
    {
        foreach (var name in new[] { "town-v2-seed3-12min.json", "town-v3-seed3-river6min.json" })
        {
            string path = Path.Combine(FindRoot(), "sim.tests", "Town", "data", name);
            var t = TownSave.Load(File.ReadAllText(path));
            if (t.R != null) Assert.True(t.R.LastGood0 == Good.None && t.R.LastGood1 == Good.None, $"{name}: no last goods in a save from before");
            int come = t.BoatsCome;
            var g = Goods(t, BotKind.Payback, 3, 40);
            Assert.True(t.InRiverAge && t.BoatsCome - come >= 5, $"{name}: plays on into the second age with boats ({t.BoatsCome - come})");
            _out.WriteLine($"{name}: boats come {t.BoatsCome - come}, longest run of one good {LongestRun(g)}");
        }
    }
}
