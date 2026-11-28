using System;

namespace TideToll.Sim.Town;

public enum BoatKind : byte { Rowboat = 0, Barge = 1 }

/// <summary>What a boat is doing. Arriving: coming up from the south edge; Waiting: on the river for a free berth;
/// Moored: at a berth, taking cargo; Leaving: going back down to the south edge; Gone: slot free.</summary>
public enum BoatPhase : byte { Gone = 0, Arriving = 1, Waiting = 2, Moored = 3, Leaving = 4 }

/// <summary>One boat (saved as is). Boats live in a fixed array of TownRulesRiver.MaxBoats slots.</summary>
public sealed class BoatState
{
    public int Id = -1;              // boat number since the age began (-1: slot never used)
    public BoatKind Kind;
    public BoatPhase Phase;
    public Good Good;                // cargo wanted
    public int Want, Loaded;
    public double Patience;          // seconds left
    public int Berth = -1, WaitSlot = -1;
    public bool Request;             // a skipper's request (named, bonus doubled)
    public int Skipper;              // index into TownRulesRiver.SkipperNames
    public bool TollPaid, Filled;
    public double X, Y, PrevX, PrevY, Heading;
    public double Speed;             // n6 round 5: cells per second along the river (0 in a save from before)
}

/// <summary>The second age's whole mutable state; null in TownState.River until the age is rung in.</summary>
public sealed class RiverState
{
    public double StartTime;
    public double RenownBase;            // renown held when the age was rung in
    public double RenownScale = 1;       // renown per level-minute (TownRulesRiver.LevelCurve): the best coin rate at the ring
    // n7 retune: when the levels' renown starts to ease (TownRulesRiver.LevelEase): the ring; -1 in a save from before the
    // retune, set when it is first played on (so such a town does not jump levels when it is loaded).
    public double EaseFrom = -1;
    public int Reached;                  // river levels reached (0..12)
    // Renown of each river level before the ease, set when the level before it is reached: the renown of that level plus the
    // curve's minutes between the two (TownRulesRiver.LevelCurve) times RenownScale (n7 retune; from the green pass to the
    // retune it was times the town's best coin rate then, and a save from then keeps the values it had set). 0: not set yet (a version 3
    // save from before the green pass has none set and keeps the ring-time scale for every level).
    public double[] LevelAt = new double[12];
    public bool Seal;
    public bool[] PlotGiven = Array.Empty<bool>();
    public bool[] LinkOpen = Array.Empty<bool>();
    public bool FerryOffered, FerryBought, BerthOffered, BerthBought, CraneOffered;
    public int Crane, Prices, WoolValue, ClothValue, Raft, Rope, Toll, Winch;
    public int Cottages;                 // river cottages given (each houses TownRules.PerCottage)

    public BoatState[] Boats = Array.Empty<BoatState>();
    public int ReachHolder = -1;         // n6 round 5: the boat under way in the landing reach (-1: none)
    public double NextBoatAt;
    public int BoatsCome, BoatsFilled, BoatsShort, BoatRequestsMet;
    /// <summary>n6 round 9: the goods the last two boats came for (newest first; None in a save from before), so no more
    /// than two in a row ask for the same good (TownRulesRiver.SameGoodRun).</summary>
    public Good LastGood0 = Good.None, LastGood1 = Good.None;

    // Ferry: raft position 0 (near bank) .. 1 (far bank); Dir +1 to far, -1 to near, 0 docked.
    public double RaftPos, RaftDock;
    public int RaftDir;
    public int[] Aboard = new int[16];
    public int AboardN;
    public int RaftTrips;

    // Drawbridge: Lift 0 (down) .. 1 (up for a boat).
    public double Lift;
    public int OnDraw;                   // walkers on the drawbridge now
    public int OnFord, OnFoot;           // walkers on the ford and the footbridge now
    public int Lifts;

    public int PastureBusy, WeaverBusy;

    // Counts by RiverLinkKind (Lane unused): crossings made and seconds the crossing existed.
    public long[] Crossed = new long[5];
    public double[] OpenSeconds = new double[5];
    public double EarnedLanding, EarnedToll, EarnedMarket;
    public double[] EarnedBy = new double[6];   // by Good, second age only
    public long[] Delivered = new long[6];      // by Good, second age only
    public long Tolls;
    public bool[] Achieved = new bool[16];
}
