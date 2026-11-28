using TideToll.Sim.Town;
using Xunit.Abstractions;
using T = TideToll.Sim.Town.Town;

namespace TideToll.Sim.Tests.Town;

/// <summary>
/// n6 round 9 (the code review): states built by hand that the bots may never stumble into, each played on under the
/// traffic test's checks: the deadlock at post 0, a town saved under the old rule with boats in the stream both ways,
/// and the drawbridge bought with a hull in its passage.
/// </summary>
public class TownBoatCasesTests
{
    private readonly ITestOutputHelper _out;
    public TownBoatCasesTests(ITestOutputHelper o) { _out = o; }

    /// <summary>Seed 1 played into the second age until boats come, then every boat cleared, both berths bought.</summary>
    private static T RiverTown()
    {
        var t = new T(1);
        var bot = new TownBot(BotKind.Payback, 1) { PlayOn = true };
        while (!(t.InRiverAge && t.BoatsCome >= 3)) { t.Step(); bot.Act(t); }
        while (!t.HighWater) t.Step();          // (high water: a new boat may come at once)
        t.R!.BerthBought = true;
        foreach (var b in t.R.Boats) { b.Phase = TideToll.Sim.Town.BoatPhase.Gone; b.Berth = b.WaitSlot = -1; b.Speed = 0; }
        t.R.ReachHolder = -1;
        return t;
    }

    private static void Put(T t, int slot, int id, TideToll.Sim.Town.BoatKind kind, TideToll.Sim.Town.BoatPhase phase, int berth, int waitSlot, double x, double y)
    {
        var b = t.R!.Boats[slot];
        b.Id = id; b.Kind = kind; b.Phase = phase; b.Berth = berth; b.WaitSlot = waitSlot; b.X = b.PrevX = x; b.Y = b.PrevY = y;
        b.Speed = 0; b.Want = 50; b.Loaded = 0; b.Patience = 100; b.Good = Good.Grain;
    }

    private static void At(T t, int place, TideToll.Sim.Town.BoatKind kind, out double x, out double y) => T.PlacePose(t.RiverPlan!, place, (int)kind, out x, out y, out _, out _);

    private static TownBoatTrafficTests.Stats Play(T t, double seconds)
    {
        var s = new TownBoatTrafficTests.Stats();
        var wait = new double[TownRulesRiver.MaxBoats];
        for (long k = 0; k < (long)(seconds * TownRules.TickHz); k++) { t.Step(); TownBoatTrafficTests.CheckTick(t, s, wait); }
        return s;
    }

    /// <summary>The review's deadlock: Z lies at post 0 given berth 1 (its slot cleared), V at berth 0 turns to go out, a
    /// new boat may come. Before the fix the new boat was sent to post 0 (still under Z), V waited for it, it waited for
    /// the post, Z waited for V: nothing moved again. Now no boat is given a place another lies at (checked
    /// every tick; without the fix the new boat is given post 0 at 0.0 s), V goes, Z moors, nothing stands still too long.</summary>
    [Fact]
    public void TheBoatAtThePostGivenABerthDoesNotLockTheRiver()
    {
        var t = RiverTown();
        At(t, T.PlacePost0, TideToll.Sim.Town.BoatKind.Rowboat, out double zx, out double zy);
        At(t, 0, TideToll.Sim.Town.BoatKind.Rowboat, out double vx, out double vy);
        Put(t, 0, 900, TideToll.Sim.Town.BoatKind.Rowboat, TideToll.Sim.Town.BoatPhase.Arriving, 1, -1, zx, zy);       // Z: at the post, bound for berth 1
        Put(t, 1, 901, TideToll.Sim.Town.BoatKind.Rowboat, TideToll.Sim.Town.BoatPhase.Moored, 0, -1, vx, vy);        // V: at berth 0, full: goes out this tick
        t.R!.Boats[1].Loaded = t.R.Boats[1].Want;
        t.R!.NextBoatAt = t.Time;                                                  // X may come at once
        var s = new TownBoatTrafficTests.Stats();
        var wait = new double[TownRulesRiver.MaxBoats];
        bool zMoored = false;
        string given = "";
        for (long k = 0; k < 300L * TownRules.TickHz; k++)
        {
            // (the deadlock's first step: a new boat given a waiting place that a boat still lies at)
            bool lying0 = t.WaitPlaceLying(0), lying1 = t.WaitPlaceLying(1);
            int come = t.BoatsCome;
            t.Step(); TownBoatTrafficTests.CheckTick(t, s, wait);
            foreach (var o in t.R!.Boats)
                if (o.Id >= come && o.Phase != TideToll.Sim.Town.BoatPhase.Gone && (o.WaitSlot == 0 && lying0 || o.WaitSlot == 1 && lying1) && given == "")
                    given = $"boat {o.Id} sent to waiting place {o.WaitSlot} at {k / (double)TownRules.TickHz:0.0} s while a boat lay there";
            if (t.R!.Boats[0].Id == 900 && t.R.Boats[0].Phase == TideToll.Sim.Town.BoatPhase.Moored) zMoored = true;
        }
        var z = t.R!.Boats[0];
        _out.WriteLine($"Z {z.Phase} berth {z.Berth}; V {t.R.Boats[1].Phase}; longest stall {s.LongestStall:0.0} s, meeting {s.Meet}, touch {s.Touch}");
        Assert.True(given == "", given);
        Assert.True(zMoored, "Z never reached its berth");
        Assert.True(s.LongestStall <= TownBoatTrafficTests.WaitMax, $"the river stood still {s.LongestStall:0.0} s");
        Assert.True(s.Meet == 0 && s.Touch == 0 && s.Bank == 0, s.First + s.FirstTouch + s.FirstBank);
    }

    /// <summary>A town saved under the earlier rule with a boat going out above a boat coming in, both in the stream off
    /// the line: loaded, they never meet (the one going out is settled away: it was leaving).</summary>
    [Fact]
    public void AnOldSaveWithBoatsBothWaysNeverMeets()
    {
        var t = RiverTown();
        var rp = t.RiverPlan!;
        double yOut = t.StretchBottom + 12, yIn = yOut + 25;
        Put(t, 0, 910, TideToll.Sim.Town.BoatKind.Barge, TideToll.Sim.Town.BoatPhase.Leaving, -1, -1, T.LineAt(rp, 1, yOut) - 0.7, yOut);
        Put(t, 1, 911, TideToll.Sim.Town.BoatKind.Rowboat, TideToll.Sim.Town.BoatPhase.Arriving, 0, -1, T.LineAt(rp, 0, yIn) + 0.6, yIn);
        var u = TownSave.Load(TownSave.Save(t));
        var s = Play(u, 200);
        _out.WriteLine($"after loading: meeting {s.Meet}, touch {s.Touch}, bank {s.Bank}, longest stall {s.LongestStall:0.0} s; boats {u.R!.Boats[0].Phase}/{u.R.Boats[1].Phase}");
        Assert.True(s.Meet == 0 && s.Touch == 0 && s.Bank == 0, s.First + s.FirstTouch + s.FirstBank);
    }

    /// <summary>The drawbridge bought with a hull in its passage: built standing up, the raising counted and told (it
    /// was read after the snap and lost), and no hull ever under a lowered leaf.</summary>
    [Fact]
    public void TheDrawbridgeBoughtOverAHullIsBuiltRaised()
    {
        var t = RiverTown();
        var rp = t.RiverPlan!;
        int link = rp.LinkOf(RiverLinkKind.Drawbridge);
        t.R!.LinkOpen[link] = false; t.R.Lift = 0;
        double y = rp.DrawRow + 0.5;
        Put(t, 0, 920, TideToll.Sim.Town.BoatKind.Rowboat, TideToll.Sim.Town.BoatPhase.Arriving, 0, -1, T.LineAt(rp, 0, y), y);
        t.R.ReachHolder = 0;
        t.Step();
        long lifts = t.R.Lifts;
        var ev = new List<TownEvent>(); t.DrainEvents(ev);
        t.R.LinkOpen[link] = true;
        t.Step();
        t.DrainEvents(ev);
        Assert.True(t.R.Lift >= 1, $"built standing up (lift {t.R.Lift})");
        Assert.Equal(lifts + 1, t.R.Lifts);
        Assert.Contains(ev, e => e.Kind == TownEventKind.DrawbridgeRaised);
        var s = Play(t, 60);
        Assert.True(s.UnderLeaf == 0 && s.WalkerWithHull == 0, s.First);
    }
}
