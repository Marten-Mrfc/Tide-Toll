using System;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// Night 6, round 5: the drawing decides nothing about traffic. The simulation is the only place where a boat waits
/// (TownRiverBoats.cs: the landing reach's one right of way, the drawbridge's passage, a boat length behind the boat
/// ahead); the boat is drawn where it has it, between its last two ticks. The drawbridge's leaf as drawn is the simulation's, between its last
/// two ticks.
/// </summary>
public partial class RiverBoats
{
    private float _leaf, _leafPrev;

    /// <summary>Per tick: the leaf as the simulation has it.</summary>
    private void LeafTick(Town t)
    {
        _leafPrev = _leaf;
        _leaf = (float)t.DrawbridgeAngle;
    }

    /// <summary>Ticks the driver ran without telling (a test's RunBot, a load): the leaf at the simulation's angle now.</summary>
    private void LeafJump(Town t) { _leaf = _leafPrev = (float)t.DrawbridgeAngle; }

    /// <summary>The leaf as drawn this frame: the simulation's, between its last two ticks (never lower than it is now).</summary>
    public float LeafShown(float a, float sim) => Math.Max(sim, _leafPrev + (_leaf - _leafPrev) * a);

    /// <summary>For tests: whether a villager stands on the drawbridge's span (map cells, with a margin).</summary>
    public bool WalkerOnBridge(Town t, double margin = 0)
    {
        int dr = _river?.Shape.DrawRow ?? -1;
        if (dr < 0 || !t.CrossingExists(RiverLinkKind.Drawbridge)) return false;
        double w = _river!.WestAt(dr + 0.5) - 0.3 - margin, e = _river.EastAt(dr + 0.5) + 0.3 + margin;
        for (int i = 0; i < t.VillagerCount; i++)
        {
            var v = t.Villager(i);
            if (v.Y > dr - 0.2 - margin * 0.5 && v.Y < dr + 1.2 + margin * 0.5 && v.X > w && v.X < e) return true;
        }
        return false;
    }

    /// <summary>For tests: the drawn (interpolated) bow of boat i.</summary>
    public double[] DrawnHeading = Array.Empty<double>();
}
