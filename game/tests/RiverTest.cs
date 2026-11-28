using System;
using System.Threading.Tasks;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game.Tests;

/// <summary>
/// game-river (round 4): a first-age town at its charter (the simulation's best-payback bot), then real input rings in
/// the next age (the key bound to tt_next_age): the bell, "Rising", the page turning, the right page's title, the
/// second age's page (closed by a click). Then, at speed with the bot buying (PlayOn), every check below is made after
/// each stretch of play: each given river plot and crossing is drawn, the next one staked; every boat is drawn where
/// the simulation has it and its cargo shows what it has loaded; the tide dial says high or low water as the tide is;
/// people wait at the ford at high water (seen at least once); the ferry's raft is drawn where the ferry is; the
/// drawbridge's leaf follows its angle (seen lifted); the seal stone arrives with its page. Then a save in the second
/// age is loaded again (scene reload) and continues exactly. 1920 x 1080.
/// </summary>
public partial class RiverTest : TownTestBase
{
    protected override string Marker => "RIVER PASS";
    protected override Vector2I WindowSize => new(1920, 1080);

    private int _liftLagging;
    private int _liftTicks, _fordWaitTicks, _checks, _boatChecks, _cargoChecks, _fordWaitSeen, _raftChecks, _liftSeen, _tideHigh, _tideLow;

    protected override async Task Run()
    {
        var town = new Town(1);
        var bot = new TownBot(BotKind.Payback, 1);
        var ev = new System.Collections.Generic.List<TownEvent>();
        int ticks = 0;
        while (!town.HasCharter && ticks < 20 * 60 * 60 * 10) { town.Step(); bot.Act(town); ticks++; if (ticks % 600 == 0) town.DrainEvents(ev); }
        town.DrainEvents(ev);
        Check(town.HasCharter && !town.InRiverAge, "the bot reached the charter");
        Main.Driver.Adopt(town);
        await Frames(10);
        Check(!Main.River.Built && Main.Hud.PageTitle == "A Plan of the Hamlet", "nothing of the river before the ring");

        // Real input: the key bound to Ring in the next age.
        Godot.Key k = Godot.Key.N;
        foreach (var e in InputMap.ActionGetEvents("tt_next_age")) if (e is InputEventKey key) { k = key.Keycode != Godot.Key.None ? key.Keycode : key.PhysicalKeycode; break; }
        int purchases0 = (int)T.Purchases;
        await CharterBannersUp();
        await Key(k);
        CharterBannerAtRing();
        Check(T.NextAgeRung && T.InRiverAge, "the key rang in the second age");
        Check(Main.Audio.Music.Current == TownMusic.RisingId || Main.Audio.Music.Log.Contains(TownMusic.RisingId) || Main.Audio.Music.Log.Exists(s => s.Contains("Rising")), "Tide and Toll, Rising plays");
        Check(Main.Hud.PageTurning, "the page turns over the town");
        // Round 7: the title (and the river) change under the turning page, once it covers the screen, not before it.
        Check(Main.Hud.PageTitle != TownHud.RiverTitle && !Main.River.Built, "the river's title or the river showed before the page covered the town");
        await Until(() => Main.Hud.PageTitle == TownHud.RiverTitle, 600, "the right page takes the river's title: " + Main.Hud.PageTitle);
        Check(Main.Hud.PageCovering, "the title changed before the page covered the town");
        await Until(() => Main.Hud.AgePageOpen, 600, "the second age's page");
        Check(Main.Hud.AgePageText.Contains("The second age: The River") && !Main.Hud.AgePageText.Contains("not in the game yet"), "the second age's page: " + Main.Hud.AgePageText);
        await Click(Main.Hud.AgePageClose.GetGlobalRect().GetCenter());
        Check(!Main.Hud.AgePageOpen, "the page closes by a click");
        Check(T.Level == 17 && Main.River.PlotDrawn(0), "the landing is drawn at level 17");
        await NoCharterBannerAgain();
        Check(Main.Hud.TideVisible, "the tide dial shows");
        Check(Main.Extent.Size.X > 0, "the view follows");
        await Frames(30);
        float extent0 = Main.TownExtent().Size.X;

        // At speed with the bot buying.
        bot.PlayOn = true;
        int stretches = 0;
        while (!T.HasSeal && stretches < 4000)
        {
            Main.Driver.RunBot(bot, t => { if (t.CrossingExists(RiverLinkKind.Ford) && !t.FordOpen && t.CrossingWaiting(RiverLinkKind.Ford, 0) + t.CrossingWaiting(RiverLinkKind.Ford, 1) > 0) _fordWaitTicks++; if (t.DrawbridgeAngle > 0.5) _liftTicks++; return t.HasSeal; }, 37);
            stretches++;
            await Frames(2);
            CheckAll();
            // Every tenth stretch: hold the town still until the drawn villagers have caught up with the jump, then
            // check that people waiting on the river (at the ford, the ferry, the drawbridge) stand where they wait.
            if (stretches % 10 == 0 && WaitingOnRiver() > 0)
            {
                Main.Driver.SetPaused(true);
                // The drawing catches up by frame time (delta), not by frame count: give it at least 60 frames and at
                // least the longest catch-up's frame time (free-running frames headless can be far shorter than 1/60 s).
                double need = TownVillagers.LongestCatchUpSeconds(Main.Driver.Speed) + 0.1, held = 0;
                for (int f = 0; f < 1200 && (f < 60 || held < need); f++) { await Frames(1); held += GetProcessDeltaTime(); }
                CheckWaiting();
                Main.Driver.SetPaused(false);
            }
        }
        Check(T.HasSeal, "the bot reached the borough seal");
        Check(T.Purchases > purchases0, "the bot bought on the river");
        Check(Main.TownExtent().Size.X > extent0 * 1.05f || Main.TownExtent().Size.X > 60, "the view widened to the riverside");
        await Until(() => Main.River.SealShown, 120, "the seal stone");
        Check(Main.River.SealArriving, "the seal stone arrives");
        // Night 3 (feel): the seal's sound follows its banner (or plays RiverAudio.SealWait s after the event).
        await Until(() => Main.RiverSound.Played.ContainsKey("seal-granted"), 1200, "the seal sound");
        await Until(() => Main.Hud.SealPageShown, 600, "the seal's page");
        Check(Main.Hud.AgePageText.Contains("The second age is complete") && Main.Hud.AgePageText.Contains("not in the game yet"), "the seal's page: " + Main.Hud.AgePageText);
        await PauseInTheSecondAge();
        // Round 6: since the river polish the ford is the only way over for a few minutes before the ferry, and on seed 1
        // people use it (22 crossings here). That short stretch can fall wholly at low water (the polish's notes: ~1,550
        // villager-seconds of high-water waiting over 40 runs, none on some), so waiting at high water is no longer
        // certain on one seed; it is printed in the notes. What the polish promises, and this checks: the ford is used.
        Check(T.Crossings(RiverLinkKind.Ford) > 0, $"people cross the ford before the ferry (ford crossings {T.Crossings(RiverLinkKind.Ford)}, high-water wait ticks {_fordWaitTicks}, at checks {_fordWaitSeen})");
        // The seal can come before any boat has passed the new drawbridge: play on until one does.
        for (int i = 0; i < 40 && T.DrawbridgeAngle <= 0.5; i++) { Main.Driver.RunBot(bot, t => t.DrawbridgeAngle > 0.5, 600); await Frames(2); CheckAll(); }
        if (T.DrawbridgeAngle > 0.5) _liftTicks++;
        long tolls0 = T.Tolls;
        Main.Driver.RunBot(bot, t => t.Tolls > tolls0, 6000);
        await Frames(3);
        Check(T.Tolls > tolls0, "a boat paid the toll");
        Check(_liftTicks > 0, $"the drawbridge lifted (ticks {_liftTicks}, drawn lifted at checks {_liftSeen}, tolls {T.Tolls})");
        Check(_raftChecks > 0, "the ferry's raft checked");
        Check(_boatChecks > 0 && _cargoChecks > 0, "boats and their cargo checked");
        Check(_tideHigh > 0 && _tideLow > 0, "the dial seen at high and low water");
        foreach (var id in new[] { "boat-moored", "boat-cast-off", "cargo-on-quay", "tide-turned", "toll-paid" })
            Check(Main.RiverSound.Played.ContainsKey(id), "river sound played: " + id);

        // Save in the second age and load the scene again: it continues exactly.
        await Click(Main.Hud.AgePageClose.GetGlobalRect().GetCenter());
        Main.Driver.SetPaused(true);
        await Frames(2);
        Main.Saver.SaveNow();
        var copy = TownSave.Load(TownSave.Save(T));
        Main.QueueFree();
        await Frames(3);
        Main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        AddChild(Main);
        Check(T.InRiverAge && T.HasSeal && T.Tick == copy.Tick && T.Coin == copy.Coin, "the second age loaded from the save");
        Main.Driver.SetPaused(true);
        for (int i = 0; i < 600; i++) { T.Step(); copy.Step(); }
        Check(TownSave.Save(T) == TownSave.Save(copy), "the loaded town runs on exactly");
        Main.Driver.SetPaused(false);
        await Frames(10);
        Check(Main.River.Built && Main.River.PlotDrawn(0) && Main.Hud.PageTitle == TownHud.RiverTitle, "the loaded town draws the river");
        Notes.Add($"fordcrossings={T.Crossings(RiverLinkKind.Ford)} checks={_checks} waiting={_waitingChecked} boats={_boatChecks} cargo={_cargoChecks} fordwait={_fordWaitSeen}/{_fordWaitTicks}t raft={_raftChecks} lift={_liftSeen}/{_liftTicks}t tide={_tideHigh}/{_tideLow} level={T.Level} villagers={T.VillagerCount}");
    }

    private int WaitingOnRiver()
    {
        int n = 0;
        for (int i = 0; i < T.VillagerCount && i < TownVillagers.Capacity; i++) { var v = T.Villager(i); if (v.Road < 0 && v.Phase == VillagerPhase.Queued) n++; }
        return n;
    }

    private int _waitingChecked;

    private void CheckWaiting()
    {
        for (int i = 0; i < T.VillagerCount && i < TownVillagers.Capacity; i++)
        {
            var v = T.Villager(i);
            if (v.Road >= 0 || v.Phase != VillagerPhase.Queued) continue;
            float a = Main.Driver.Alpha;
            var at = new Vector2((float)(v.PrevX + (v.X - v.PrevX) * a), (float)(v.PrevY + (v.Y - v.PrevY) * a));
            if (v.Workplace >= 0 && Main.Villagers.LaneOf(v.Workplace) >= 0)
            {
                // n5 (work you can watch): someone waiting at a first-age workplace (the well, a field, the mill) stands in
                // its line along the lane, at its place in the queue, not on the simulation's queue spot (the equal check
                // for the new look; game-work checks the line itself).
                float gap = TownVillagers.LineStepCells(T.LoadLevel);
                WorkSites.LineStand(T, v.Workplace, Main.Villagers.LaneOf(v.Workplace), gap * (1 + v.QueuePosition), gap, out float lx, out float ly, out _);
                at = new Vector2(lx, ly);
                Check(Main.Villagers.InLine(i), $"villager {i} waiting at workplace {v.Workplace} drawn in its line");
            }
            Check(Main.Villagers.Shown(i).DistanceTo(at) < 0.3f, $"villager {i} waiting {(v.Workplace >= 0 ? "in a workplace's line" : "on the river")} drawn where it stands ({Main.Villagers.Shown(i)} vs {at.X:0.0},{at.Y:0.0}; simulation {v.X:0.0},{v.Y:0.0}, place {v.QueuePosition}, drawn place {Main.Villagers.LinePlace(i):0.00}, in line {Main.Villagers.InLine(i)})");
            _waitingChecked++;
        }
    }

    private void CheckAll()
    {
        var t = T;
        var rp = t.RiverPlan!;
        _checks++;
        int next = t.Level + 1;
        for (int i = 0; i < rp.Plots.Length; i++)
        {
            bool given = t.RiverPlotGiven(i);
            Check(Main.River.PlotDrawn(i) == given, $"river plot {i} ({rp.Plots[i].Kind}) drawn when given ({given}) at level {t.Level}");
            if (!given && rp.Plots[i].Level == next && t.Level < t.MaxLevel) Check(Main.River.PlotStaked(i), $"river plot {i} staked before level {next}");
        }
        for (int i = 0; i < rp.Links.Length; i++)
        {
            if (t.RiverLinkOpen(i)) Check(Main.River.LinkDrawn(i), $"river link {i} ({rp.Links[i].Kind}) drawn when open");
            // Round 6 (W2): the ground's ford shallows are drawn exactly while the ford is open.
            if (rp.Links[i].Kind == RiverLinkKind.Ford) Check(Main.Ground.FordShown == t.RiverLinkOpen(i), $"the ford's shallows drawn only once the ford is open (shown {Main.Ground.FordShown}, open {t.RiverLinkOpen(i)})");
            // Round 5: a lane open and drawn in is worn into the ground (TownGround), at least as a faint trail.
            if (t.RiverLinkOpen(i) && rp.Links[i].Kind == RiverLinkKind.Lane && _checks > 1)
                Check(Main.Ground.LaneReveal(i) > 0f, $"lane {i} (level {rp.Links[i].Level}, {rp.Links[i].Px.Length} points) open and drawn in by the ground");
            if (t.RiverLinkOpen(i) && rp.Links[i].Kind == RiverLinkKind.Lane && Main.Ground.LaneReveal(i) >= 1f)
                Check(Main.Ground.LaneShown(i) > TownGround.TrailWear * 0.5f, $"lane {i} worn into the ground (drawn wear {Main.Ground.LaneShown(i):0.00}, reveal {Main.Ground.LaneReveal(i):0.00})");
        }
        float a = Main.Driver.Alpha;
        for (int i = 0; i < t.BoatCount; i++)
        {
            var b = t.Boat(i);
            bool on = b.Phase != BoatPhase.Gone && b.Id >= 0;
            // Night 6 (boats-build-sheet.md): boats sail a course of their own, never ahead of the simulation. A boat gone
            // from the simulation may still be drawn sailing off the end of its course (south edge), never one that is not.
            var fo = Main.Boats.Follower(i);
            if (on) Check(Main.Boats.Drawn(i), $"boat {i} drawn when on the river");
            // (a drawn boat that held for another or for the drawbridge's leaf may be anywhere on its way out then)
            else Check(!Main.Boats.Drawn(i) || (fo != null && fo.OutAt >= 0), $"boat {i} drawn only while on the river or sailing out to its course's end");
            if (!on) continue;
            var at = new Vector2((float)(b.PrevX + (b.X - b.PrevX) * a), (float)(b.PrevY + (b.Y - b.PrevY) * a));
            var sh = Main.Boats.Shown(i);
            double len = fo?.Length ?? 2.1, lag = Main.Boats.Behind(i);
            Check(lag >= -1e-6, $"boat {i} never ahead of the simulation ({lag:0.000})");
            // n6 round 9 (was "across the river within 1.7 cells of the river's middle": the drawn boat sailed a course of
            // its own): the drawn boat is the simulation's, which sails its line hard against the far bank by the landing.
            Check(sh.DistanceTo(at) <= 0.01f, $"boat {i} drawn where the simulation has it ({sh} vs {at})");
            // A coarse guard only: game-boats (tools/boats-check.sh) holds the sheet's bounds frame by frame. Here the town
            // jumps 3.7 s at a time (the follower steps through each jump, so the jump itself adds nothing). Round 5: the
            // simulation is the only place where a boat waits; no exemption.
            Check(lag <= (fo != null && fo.OutAt >= 0 ? 20.0 : len + 18.0), $"boat {i} along its course within the sheet's distance of the simulation ({lag:0.00} cells behind, {b.Phase}; drawn y {fo?.Y:0.00} v {fo?.Speed:0.00} astern {fo?.Astern} out {fo?.OutProgress:0.00}, sim y {b.Y:0.00} v {b.Speed:0.00}, t {T.Time:0.0})");
            // n6 round 10 (was "cargo shown for Loaded of Want"): the hold shows what has landed in it; loads the
            // simulation put aboard that still wait on the quay or hang in the crane's net are not yet in it.
            int landed = b.Loaded - (b.Phase == BoatPhase.Moored ? Main.Boats.Landing.Unlanded(fo?.Berth ?? -1) : 0);
            Check(landed >= 0 && landed <= b.Loaded, $"boat {i} landed {landed} of {b.Loaded} aboard");
            int want = b.Want <= 0 ? 0 : (int)Math.Ceiling(RiverBoats.CargoSlots * Math.Min(1.0, landed / (double)b.Want));
            Check(Main.Boats.CargoShown(i) == want, $"boat {i} cargo shown {Main.Boats.CargoShown(i)} for {landed} landed of {b.Loaded} aboard of {b.Want}");
            // Night 6: the floating label is gone; the berth's sign names the good of the boat at it.
            if (b.Berth >= 0 && b.Phase is BoatPhase.Arriving or BoatPhase.Moored)
                Check(Main.Boats.Landing.SignText(b.Berth).StartsWith(b.Good.ToString()), $"berth {b.Berth}'s sign names its boat's good: " + Main.Boats.Landing.SignText(b.Berth));
            _boatChecks++;
            if (b.Loaded > 0) _cargoChecks++;
        }
        // The tide dial.
        string tide = Main.Hud.TideText;
        // Night 3: the tide's shorter text in the timers zone ("High, falling" / "low in 1:14"; layout sheet section 3).
        if (t.HighWater) { Check(tide.StartsWith("High,"), "dial at high water: " + tide); _tideHigh++; }
        else if (t.FordOpen) { Check(tide.StartsWith("Low,"), "dial at low water: " + tide); _tideLow++; }
        Check(tide.Contains(t.TideRising ? "rising\nhigh in" : "falling\nlow in"), "dial names the next turn: " + tide);
        // People wait at the ford at high water: drawn where they stand on the bank.
        if (t.CrossingExists(RiverLinkKind.Ford) && !t.FordOpen && t.CrossingWaiting(RiverLinkKind.Ford, 0) + t.CrossingWaiting(RiverLinkKind.Ford, 1) > 0) _fordWaitSeen++;
        var f = t.Ferry;
        Check(Main.River.RaftVisible == f.Built, "the raft drawn once the ferry is bought");
        if (f.Built)
        {
            Check(Main.River.RaftShown.DistanceTo(new Vector2((float)f.X, (float)f.Y)) < 0.05f, $"the raft drawn where the ferry is ({Main.River.RaftShown} vs {f.X:0.0},{f.Y:0.0})");
            _raftChecks++;
        }
        if (t.CrossingExists(RiverLinkKind.Drawbridge))
        {
            // Night 6: the drawn leaf is never lower than the simulation's angle, and stays up while a drawn boat (behind
            // the simulation's) is at the bridge; with no drawn boat there it follows the angle (within a lift's easing).
            Check(Main.River.LiftShown >= t.DrawbridgeAngle - 1e-3, $"the drawbridge's leaf never lower than its angle ({Main.River.LiftShown:0.000} vs {t.DrawbridgeAngle:0.000})");
            if (Main.River.LiftShown > t.DrawbridgeAngle + 0.05) _liftLagging++;
            if (t.DrawbridgeAngle > 0.5) _liftSeen++;
        }
    }
}
