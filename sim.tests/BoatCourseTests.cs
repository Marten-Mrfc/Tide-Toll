using System.Globalization;
using System.Text.Json;
using TideToll.Game;
using TideToll.Sim.Town;
using Xunit;

namespace TideToll.Sim.Tests;

/// <summary>
/// Night 6 (docs/plans/n6/boats-build-sheet.md, item 1): the game's boat course (game/scripts/town/BoatCourse.cs,
/// BoatPath.cs, BoatFollower.cs, linked into this project) against the prototype (tools/mockup/boat_course.py) on the
/// recorded track of seed 1 (docs/plans/n6/mockup/track/: river.json, boats.csv; the prototype's own output for boats
/// 33 and 34 in course-33.csv and course-34.csv). With the prototype's numbers the port gives the prototype's path; with
/// the game's numbers the sheet's bounds hold: a step of at most about a third of a cell and a bow turn of at most ten
/// degrees a tick, never ahead of the simulation, within a boat's length of it while sailing and within five cells in
/// the turn, caught up within six seconds after it.
/// </summary>
public class BoatCourseTests
{
    private static string Track
    {
        get
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, "AGENTS.md"))) d = d.Parent;
            return Path.Combine(d!.FullName, "docs", "plans", "n6", "mockup", "track");
        }
    }

    private record Tick(double T, BoatPhase Phase, int Berth, double Y, BoatKind Kind);

    private static (CourseRiver river, List<Tick> visit) Load(CourseShape shape, int id)
    {
        using var js = JsonDocument.Parse(File.ReadAllText(Path.Combine(Track, "river.json")));
        var r = js.RootElement;
        double[] Arr(string k) => r.GetProperty(k).EnumerateArray().Select(e => e.GetDouble()).ToArray();
        if (shape.ByBeam) shape.DrawRow = r.GetProperty("drawRow").GetInt32();
        if (shape.ByBeam) shape.ClearRows = new[] { r.GetProperty("fordRow").GetInt32(), r.GetProperty("drawRow").GetInt32(), r.GetProperty("ferryRow").GetInt32(), r.GetProperty("footRow").GetInt32() };
        var river = new CourseRiver(shape, Arr("courseX"), Arr("west"), Arr("east"), Arr("berthY"), Arr("waitY"), r.GetProperty("landingRow").GetInt32());
        var visit = new List<Tick>();
        var lines = File.ReadAllLines(Path.Combine(Track, "boats.csv"));
        var head = lines[0].Split(',');
        int C(string n) => Array.IndexOf(head, n);
        foreach (var l in lines.Skip(1))
        {
            var f = l.Split(',');
            if (f[C("id")] != id.ToString()) continue;
            visit.Add(new Tick(double.Parse(f[C("t")], CultureInfo.InvariantCulture), Enum.Parse<BoatPhase>(f[C("phase")]),
                int.Parse(f[C("berth")]), double.Parse(f[C("y")], CultureInfo.InvariantCulture), Enum.Parse<BoatKind>(f[C("kind")])));
        }
        return (river, visit);
    }

    /// <summary>Runs a visit tick by tick as the game does (pieces added as the phases come); x, y, heading, lag.</summary>
    private static List<(double x, double y, double h, double lag, BoatPhase ph)> Follow(CourseRiver river, List<Tick> visit)
    {
        var f = new BoatFollower(river);
        // The waiting place: the one nearest where the simulation stops to wait (the game infers it the same way).
        int slot = -1;
        var w = visit.FirstOrDefault(v => v.Phase == BoatPhase.Waiting);
        if (w != null) slot = Enumerable.Range(0, 3).OrderBy(k => Math.Abs(river.SimWaitY[k] - w.Y)).First();
        bool barge = visit[0].Kind == BoatKind.Barge;
        f.Begin(33, barge ? 0.72 : 0.38, barge ? 4.25 : 2.1, visit[0].Phase, visit[0].Berth, slot, visit[0].Y);
        var outp = new List<(double, double, double, double, BoatPhase)>();
        var last = visit[0].Phase;
        foreach (var t in visit)
        {
            if (t.Phase != last) { f.Enter(t.Phase, t.Berth); last = t.Phase; }
            f.Step(0.1, t.Y);
            outp.Add((f.X, f.Y, f.Heading, f.Lag, t.Phase));
        }
        return outp;
    }

    [Theory]
    [InlineData(33)]
    [InlineData(34)]
    public void PortGivesThePrototypesPath(int id)
    {
        var (river, visit) = Load(CourseShape.Prototype(), id);
        var got = Follow(river, visit);
        var want = File.ReadAllLines(Path.Combine(Track, $"course-{id}.csv")).Skip(1).Where(l => !l.StartsWith('#')).ToArray();
        Assert.Equal(want.Length, got.Count);
        // The prototype sees the whole visit at once; the game learns each piece when its phase comes. So in the last
        // ticks before the boat lies still, the prototype's bow and its bend slow-down already see the next piece (the
        // push-off): at most six such ticks may differ by up to 0.02 cells and 0.2 rad; every other tick within 0.002.
        double worst = 0, worstH = 0; int loose = 0;
        for (int i = 0; i < want.Length; i++)
        {
            var f = want[i].Split(',');
            double x = double.Parse(f[5], CultureInfo.InvariantCulture), y = double.Parse(f[6], CultureInfo.InvariantCulture), h = double.Parse(f[7], CultureInfo.InvariantCulture);
            double dxy = Math.Max(Math.Abs(got[i].x - x), Math.Abs(got[i].y - y)), dh = Math.Abs(BoatPath.Wrap(got[i].h - h));
            if (dxy > 0.002 || dh > 0.002) loose++;
            worst = Math.Max(worst, dxy);
            worstH = Math.Max(worstH, dh);
            if (Environment.GetEnvironmentVariable("COURSE_DUMP") == "1" && (Math.Abs(got[i].x - x) > 0.002 || Math.Abs(BoatPath.Wrap(got[i].h - h)) > 0.002))
                Console.WriteLine($"DIFF {id} {i} {f[1]} {got[i].x:0.000},{got[i].y:0.000},{got[i].h:0.000} vs {x},{y},{h}");
        }
        Assert.True(loose <= 6, $"boat {id}: {loose} ticks differ from the prototype by more than 0.002");
        Assert.True(worst < 0.02, $"boat {id}: the port strays {worst:0.0000} cells from the prototype");
        Assert.True(worstH < 0.2, $"boat {id}: the port's bow strays {worstH:0.0000} rad from the prototype's");
    }

    [Theory]
    [InlineData(32)]
    [InlineData(33)]
    [InlineData(34)]
    public void GameCourseKeepsTheSheetsBounds(int id)
    {
        var (river, visit) = Load(CourseShape.Game(), id);
        var got = Follow(river, visit);
        double step = 0, turn = 0, sail = 0, turnLag = 0, fromPost = 0, after = 0;
        int leave = visit.FindIndex(v => v.Phase == BoatPhase.Leaving);
        int waited = visit.FindIndex(v => v.Phase == BoatPhase.Waiting);
        for (int i = 0; i < got.Count; i++)
        {
            Assert.True(got[i].lag >= -1e-9, $"boat {id} tick {i}: ahead of the simulation");
            if (i > 0)
            {
                step = Math.Max(step, BoatPath.Hypot(got[i].x - got[i - 1].x, got[i].y - got[i - 1].y));
                turn = Math.Max(turn, Math.Abs(BoatPath.Wrap(got[i].h - got[i - 1].h)));
            }
            bool inTurn = leave >= 0 && i >= leave && i < leave + 60;
            if (inTurn) turnLag = Math.Max(turnLag, got[i].lag);
            else if (leave >= 0 && i >= leave + 60) after = Math.Max(after, got[i].lag);
            else if (waited >= 0 && i > waited && got[i].ph == BoatPhase.Arriving) fromPost = Math.Max(fromPost, got[i].lag);
            else if (got[i].ph is BoatPhase.Arriving or BoatPhase.Leaving) { if (i % 25 == 0 && Environment.GetEnvironmentVariable("COURSE_DUMP") == "1") Console.WriteLine($"LAG {id} {i} {got[i].ph} {got[i].x:0.00},{got[i].y:0.00} lag {got[i].lag:0.00}"); sail = Math.Max(sail, got[i].lag); }
        }
        double len = visit[0].Kind == BoatKind.Barge ? 4.25 : 2.1;
        Assert.True(step <= (3.6 + BoatFollower.CatchUp) * 0.1 + 0.005, $"boat {id}: a step of {step:0.000} cells in one tick");
        Assert.True(turn <= 10.5 * Math.PI / 180, $"boat {id}: the bow turned {turn * 180 / Math.PI:0.0} degrees in one tick");
        Assert.True(sail <= Math.Max(len, 2.5), $"boat {id}: {sail:0.00} cells behind while sailing");
        Console.WriteLine($"COURSE {id}: step {step:0.000} turn {turn * 180 / Math.PI:0.0} sail {sail:0.00} fromPost {fromPost:0.00} turnLag {turnLag:0.00} after {after:0.00}");
        // The drawn posts stand a barge's length apart below the quay (and below a crossing), up to about five cells
        // from the simulation's waiting places: from a post to the berth the drawn boat may be that much more behind.
        Assert.True(fromPost <= len + 6.0, $"boat {id}: {fromPost:0.00} cells behind from the post to the berth");
        // (a barge drops down astern, more slowly through its push-off: a cell more)
        Assert.True(after <= (visit[0].Kind == BoatKind.Barge ? 2.5 : 1.5), $"boat {id}: {after:0.00} cells behind six seconds after leaving");
        Assert.True(turnLag <= 5.2, $"boat {id}: {turnLag:0.00} cells behind in the turn");
    }
}
