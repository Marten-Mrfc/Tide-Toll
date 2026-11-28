using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// One drawn boat's pose and phase, read from the simulation each tick (RiverBoats.Track): n6 round 9 made the drawn
/// boat the simulation's, so there is no drawn course to follow any more (the course, its path and its follower of
/// night 6 were removed in the code review of round 9). It carries what the boat's life on the water
/// (RiverBoats.Life.cs), the landing and the tests read: who it is, its hull, where it lies or sails, which way it
/// points, how fast it goes, and whether it is going out (stern first: a boat leaves astern and never turns round in
/// the river).
/// </summary>
public sealed class BoatFollower
{
    public int Id = -1, Berth = -1, Slot = -1;
    public double Beam, Length;
    public BoatPhase Phase;
    public double Speed, X, Y, Heading;
    /// <summary>Going out, stern first (the simulation has it Leaving).</summary>
    public bool Astern;

    /// <summary>This tick's pose and phase from the simulation.</summary>
    public void Mirror(int id, double beam, double length, BoatPhase phase, int berth, int slot, double x, double y, double heading, double speed)
    {
        Id = id; Beam = beam; Length = length; Phase = phase; Berth = berth; Slot = slot;
        X = x; Y = y; Heading = heading; Speed = speed; Astern = phase == BoatPhase.Leaving;
    }
}
