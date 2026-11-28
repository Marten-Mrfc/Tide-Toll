namespace TideToll.Sim.Town;

/// <summary>
/// Every number of the second age, The River (docs/plans/age2-design.md). Kept apart from TownRules so the first age's
/// numbers never move. Static fields so the balancer can try values; nothing writes them while a town runs.
/// </summary>
public static class TownRulesRiver
{
    // ---- Levels ----
    // n7 retune, the level-cost rule (docs/plans/n7/retune-progress.md). A level's renown above the renown held at the ring is
    // RenownScale (the town's best coin rate at the ring, at least LevelRateMin) times LevelCurve(i), a fixed curve: each step
    // of LevelRenown times LevelGrowth to the power of the levels before it, all times LevelMinutesScale; that renown above the
    // ring then eases by LevelEase a minute from the ring (Town.RiverLevelRenown). Nothing earned after the ring moves a level,
    // so earning more never makes the age longer and earning less never makes it shorter. Was (green pass to n7): each level
    // fixed at the level before in minutes of the town's best rate by then, so a poorer town sealed as soon or sooner.
    // Level minutes at the ring-time rate. n7 retune: level 27 (the drawbridge) 14.00 to 13.00: the ease lowers the seal's
    // renown by about a quarter while the town works through the last stretch, which shortened the drawbridge-to-seal stretch
    // (mean 6.5 to 5.3 minutes) and with it the tolls' payback (all runs 1.07 to 0.91, under its floor of 1); 13.00 gives the
    // stretch back (mean 6.5 minutes, payback 1.16). Earlier: river polish: level 22 (the ferry) 3.65 to 3.90 (a real stretch
    // of the ford alone), level 27 15.82 to 14.00 (boats pay tolls before the seal); green pass: x0.64 of rules v3's.
    public static double[] LevelRenown = { 0, 0.39, 0.89, 1.53, 2.44, 3.90, 5.12, 6.98, 9.22, 12.17, 13.00, 20.24 };
    public static double LevelRateMin = 2000;
    // n7 retune: 1.4 (new). Stands for the town's income growing through the age, which the old rule followed level by level
    // (the best rate when each level was reached was 1.0, 1.01, 1.14, 1.51, 1.96, 2.14, 2.39, 2.80, 3.36, 4.57 and 5.61 times
    // the rate at the ring, mean of the four bots on seeds 1-10: about x1.19 a level). With the ease below (levels about 2.4
    // minutes apart: x0.87 a level) 1.4 gives about x1.21 a level, the old rule's mean growth.
    public static double LevelGrowth = 1.4;
    // n7 retune: 0.06 a minute (new). The fixed curve alone passes each run's own income growth straight into its seal minute:
    // at the growth that restores the mean, the buyers sealed from 17.6 to 40.2 minutes after the ring, a wider spread than the
    // 20-35 band. Easing the levels with time makes the seal minute follow the log of a town's income rather than the income
    // itself: buyers 21.0 to 31.4 minutes. 0.03 (growth 1.19) still left 17.8 to 29.1; 0.07 (growth 1.4) thinned the floor (20.5).
    public static double LevelEase = 0.06;
    // n7 retune: 1.05 (was 1, added unused by the people builder): brings the mean seal minute back with growth and ease as
    // above (0.9 gave 23.5 / 26.9 payback / cheapest; 1.05 gives 25.1 / 27.6 against 25.9 / 26.6 before).
    public static double LevelMinutesScale = 1.05;
    /// <summary>Minutes of the ring-time rate above the renown at the ring for river level i (0..11), before the ease.</summary>
    public static double LevelCurve(int i)
    {
        double sum = 0, g = 1;
        for (int j = 1; j <= i; j++) { sum += (LevelRenown[j] - LevelRenown[j - 1]) * g; g *= LevelGrowth; }
        return sum * LevelMinutesScale;
    }
    public static string[] LevelGift =
    {
        "The landing and its road",
        "Two cottages by the river",
        "The ford and a lane on the far bank",
        "The pasture (Wool)",
        "The weaver (Cloth)",
        "The ferry",
        "A second berth",
        "Two cottages on the far bank",
        "The footbridge",
        "The crane",
        "The drawbridge",
        "The borough seal",
    };

    // ---- The tide ----
    public static double TidePeriod = 240;        // seconds for a whole cycle (high to high)
    public static double TideStart = 0.5;          // phase (0..1) of the cycle when the age is rung in: mid tide, rising... see TidePhase
    public static double HighWater = 0.6;          // boats may arrive above this level
    public static double FordOpenBelow = 0.4;      // the ford can be walked below this level

    // ---- Boats ----
    public static int MaxBoats = 3;                // on the river at once (moored, waiting or moving)
    public static double BoatGap = 15;             // seconds between two arrivals
    public static double BoatSpeed = 3.0;          // cells per second on the river (in the landing stretch)
    // n6 round 9: on the open river below the landing stretch a quarter faster (cells per second). Why: one boat moves in
    // the stretch at a time and nobody meets anybody, so a visit takes the river twice in turn; this gives back part of
    // the visits an age that boats passing each other had (the lead's order of 28 November: at most a quarter). Along the
    // line by the slope of one row's chord (TownRiverBoats.TopSpeed): on a bend inside a row up to about 1.15 times this.
    public static double OpenRiverSpeed = 3.75;
    // n6 round 9 (the lead's decision, 28 November): no more than this many boats in a row ask for the same good; the
    // next takes the next good in the town's list (TownRiver.SpawnBoat). Why: runs of four wool boats while the pasture
    // could hardly be reached came in 5 of 40 runs (seeds 1 to 10, four bots) and, with boats now taking turns, left the
    // landing idle (seed 8 cheapest: the landing's share by the middle of the age 0.284; with this rule 0.382, and every
    // band passes).
    // n6 round 9: villagers are kept off the drawbridge while a boat bound through it has its leading end this many rows
    // from the passage (TownRiverBoats.BoatNearDraw); post 0 lies further off than that (TownRiverHarbour), so a boat
    // lying there for its turn does not hold the bridge (it held it on every map: the crossing wait band).
    public static double DrawApproach = 3.0;
    public static int SameGoodRun = 2;            // (1 or 2: the river's state remembers the last two goods)
    // n6 round 5, the boats' traffic (TownRiverBoats.cs): hulls (rowboat, barge) in cells, as drawn; way gathered and lost
    // per second (cells/s^2); sideways from the line to a berth or post and back (cells/s); a gap kept at the mouth.
    // (n6 round 9: the barge 3.5 by 1.0 cells, was 4.25 by 1.0 (round 8) and 4.25 by 1.44: shorter helps most on the
    // river's stepped banks; the static proof, TownBoatProofTests.)
    // Rowboat 2.1 cells (4.2 m): the drawn model's length; barge 3.5: the longest that passes a barge lying at the
    // lower berth on 93 maps in 100 (the proof over 5000 seeds; the rest work as a stack), still more than half again a rowboat.
    public static double[] BoatLength = { 2.1, 3.5 };
    // Half beams: the drawn hulls' (1.5 m and 2.0 m across) to the nearest hundredth of a cell; the proof's margin
    // (Town.Margin) is kept outside them.
    public static double[] BoatHalfBeam = { 0.38, 0.5 };
    // Way gathered (2.5 cells/s^2: from rest to the open river's speed in a hull's length and a half) and lost (4.0:
    // the prototype's brake, tools/mockup/boat_course.py, so a boat stops inside its own length from the landing
    // stretch's speed); sideways 1.0 cells/s: a berth's or the post's step off the line (under a cell) in about a
    // second, slow enough to read as a boat coming alongside, not sliding.
    public static double BoatAccel = 2.5, BoatBrake = 4.0, BoatSideways = 1.0;
    // Cargo wanted: the town's coin per minute (at the boat's arrival) times these minutes, in units at the boat's price
    // (rowboat, barge; before the crane), at least BoatMinUnits. So boats take a steady share of the town's work at any size.
    public static double[] BoatMinutes = { 0.6, 1.4 };
    public static int BoatMinUnits = 10;
    public static double[] BoatPatience = { 150, 210 }; // seconds a boat waits once moored (rowboat, barge)
    public static double WaitPatience = 120;       // seconds a boat waits on the river for a berth before it gives up
    public static int BargeEvery = 3;              // every third boat is a barge
    // Green pass: the landing's opening. The first boat comes FirstBoatAfter seconds after the ring (at high water: the age
    // starts at high water), the first OpeningBoats boats want OpeningCargo of a normal cargo, and until they are all served
    // boats pay OpeningPremium times more, so carrying to the new landing pays from its first minutes.
    public static int OpeningBoats = 8;
    public static double FirstBoatAfter = 5, OpeningCargo = 1.0, OpeningPremium = 1.6;   // ...and until they are all served, boats pay OpeningPremium times more
    public static double FillBonus = 0.3;          // bonus when filled: this share of the cargo's whole price
    // Boats pay BoatPremium times the market price of a good (with every value factor). Boats never ask for Water.
    public static double BoatPremium = 1.6;
    // Market price of the new goods relative to the first age's: Wool = WoolRel x Grain at the market, Cloth = ClothRel x Flour
    // (each with its own value factors). The landing store pays market price when no boat wants a good.
    public static double WoolRel = 2.0, ClothRel = 1.8;
    public static double ShearTime = 3.0, WeaveTime = 4.0; // seconds of work per load
    public static int PasturePlaces = 3, WeaverPlaces = 2;

    // ---- Crossings ----
    public static double FordSpeed = 0.35;         // walking speed factor on the ford
    // People on a crossing at once (single file on the stones; the bridges are wider).
    public static int FordWidth = 3, FootWidth = 6, DrawWidth = 8;
    public static double DrawOpenShare = 0.85;     // share of the time the drawbridge is down, for its capacity estimate
    public static double BridgeSpeed = 1.0;        // footbridge and drawbridge
    public static int FerryCapacity = 3;           // people per crossing before the raft upgrade
    public static int FerryRaftStep = 1;           // more people per raft step
    public static double FerrySpeed = 1.2;         // cells per second of the raft
    public static double FerryRopeStep = 0.35;     // more speed per rope step
    public static double FerryDock = 2.0;          // seconds the raft waits at a bank to load
    public static double LiftTime = 4.0;           // seconds to lift or lower the drawbridge before the winch
    public static double WinchStep = 0.12;          // lift time shrinks by this share per winch step
    public static double TollBase = 3000;            // coin per boat that passes the drawbridge
    // more toll per toll step (n6 round 9: was 0.25; boats now take the river in turn and come one way at a time, post 0
    // lies three rows further from the drawbridge, so a few fewer pass it before the seal: "toll steps back, all runs" had
    // 1.9 % at 0.25 and has 5.3 % at 0.26 with the boats' final rule (6.1 % when first measured); a toll-only constant moves only what a toll step brings)
    public static double TollStep = 0.26;

    // ---- Purchases ----
    public static double FerryPrice = 2000, BerthPrice = 5000;
    public static double CraneBase = 4000, CraneGrowth = 1.45; public static int CraneMax = 6; public static double CraneStep = 0.25; // +25 % cargo per step
    public static double PricesBase = 1200, PricesGrowth = 1.08; public static int PricesMax = 20; public static double PricesStep = 0.04;
    public static double WoolValueBase = 1500, ClothValueBase = 2500, RiverValueGrowth = 1.08; public static int RiverValueMax = 20; public static double RiverValueStep = 0.04;
    public static double RaftBase = 4000, RaftGrowth = 1.45; public static int RaftMax = 5;
    public static double RopeBase = 3000, RopeGrowth = 1.4; public static int RopeMax = 5;
    public static double TollTrackBase = 2000, TollGrowth = 1.12; public static int TollMax = 8;   // river polish: were 2500 and 1.25 (the last steps never paid back before the seal)
    public static double WinchBase = 3000, WinchGrowth = 1.3; public static int WinchMax = 6;

    // ---- Green pass: the first age's tracks go on (index 0 = level 17 .. 11 = level 28): steps on sale beyond the first
    // age's last step (TownRules.*Max), so every river level brings new steps of Pace, Tools, each value, the bell and a third
    // extension of each first-age cottage. Prices keep the first age's growth, so the next step is always on sale somewhere
    // between cheap and dear. ----
    public static readonly int[] PaceMore = { 3, 6, 9, 12, 15, 18, 21, 24, 27, 30, 33, 36 };
    public static readonly int[] ToolsMore = { 3, 6, 9, 12, 15, 18, 21, 24, 27, 30, 33, 36 };
    public static readonly int[] ValueMore = { 3, 6, 9, 12, 15, 18, 21, 24, 27, 30, 33, 36 };
    public static readonly int[] BellTrackMore = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 };
    public static double TrackStart = 0.3, TrackGrowth = 1.08;   // first further step: this share of the first age's last price; growth of each further step
    public static readonly int[] ExtendMore = { 1, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7 };   // third extensions in all (one per first-age cottage)
    public static int ExtendMaxRiver = 3;

    // ---- Requests from skippers ----
    public static double SkipperRequestEvery = 2; // every second boat that moors carries a named request (a bigger cargo, bonus doubled)
    public static string[] SkipperNames = { "Marit", "Old Tam", "Wenna", "Hob", "Isolde", "Garth" };
}
