using System;
using System.Threading.Tasks;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game.Tests;

/// <summary>
/// Night 6 (docs/plans/n6/boats-build-sheet.md, "How it is judged" 1): boat strips (tools/boat-strips.sh: xvfb, Mobile
/// renderer, 1920 x 1080, --fixed-fps 60). A real town (seed 1, the payback bot) is played in the simulation to its
/// charter, the second age is rung in, and the bot plays on (PlayOn) until the crane stands; then nobody buys. For each
/// scene a copy of the town (<see cref="TownSave"/>: the same steps give the same town) is run ahead to find a boat:
/// "visit", one that comes straight to a berth, lies there and leaves; "wait", one that has to wait for a berth first.
/// The real town is then played to that boat's moments frame by frame at 1x, and at twelve moments the town is held,
/// one frame saved at the normal view (<see cref="WorkStrips.NormalSize"/>) and one close up, both centred on the
/// drawn boat: --out-dir/frames/boat-SCENE-{normal,close}-NN.png, captions in boat-SCENE-NN.txt; tools/boat-sheet.py
/// joins them. Nothing here depends on how boats are drawn (only <see cref="RiverBoats.Shown"/>), so the same tool
/// takes the "before" and the "after" strips.
/// </summary>
public partial class BoatStrips : TownTestBase
{
    protected override string Marker => "BOAT STRIPS PASS";
    protected override Vector2I WindowSize => GetWindow().Size;
    public const float CloseSize = 18f;
    private string _dir = "";

    private struct Visit
    {
        public int Slot, Id;
        public double Spawn, Wait, Arrive2, Moor, Leave, Gone; // game seconds (-1: did not happen)
    }

    protected override async Task Run()
    {
        _dir = ProjectSettings.GlobalizePath("res://../build/n6/strips");
        string only = "";
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--out-dir=")) _dir = a.Substring(10);
            if (a.StartsWith("--only=")) only = a.Substring(7);
        }
        System.IO.Directory.CreateDirectory(System.IO.Path.Combine(_dir, "frames"));
        RenderingServer.RenderLoopEnabled = false;
        var town = new Town(1);
        var bot = new TownBot(BotKind.Payback, 1);
        var ev = new System.Collections.Generic.List<TownEvent>();
        int ticks = 0;
        while (!town.CanRingNextAge && ticks < 20 * 60 * 60 * 10) { town.Step(); bot.Act(town); ticks++; if (ticks % 600 == 0) town.DrainEvents(ev); }
        town.DrainEvents(ev);
        Check(town.CanRingNextAge, "the strips: the bot reached the charter");
        Main.Driver.Adopt(town);
        await Frames(10);
        T.RingNextAge();
        for (int i = 0; i < 600 && !Main.River.Built; i++) await Frames(1);
        for (int i = 0; i < 5; i++)
        {
            if (Main.Hud.AgePageOpen) Main.Hud.CloseAgePage(quiet: true);
            if (Main.Menu.IsPaused) Main.Menu.Resume();
            await Frames(20);
        }
        bot.PlayOn = true;
        Main.Driver.SetPaused(true);
        Main.Driver.RunBot(bot, t => t.CraneFactor > 1.0001, 60 * 60 * TownRules.TickHz);
        Main.Driver.Advance(20);
        Main.Driver.SetSpeed(1);
        Main.Driver.SetPaused(false);
        await Frames(30);
        Notes.Add($"level={T.Level} crane={T.CraneFactor:0.00} minute={T.Time / 60:0.0}");
        foreach (var name in new[] { "visit", "wait" })
        {
            if (only.Length > 0 && Array.IndexOf(only.Split(','), name) < 0) continue;
            var v = Find(name == "wait");
            if (v.Slot < 0) { Check(false, "the strips: no boat found for " + name); continue; }
            await Film(name, v);
        }
        if (only.Length == 0 || Array.IndexOf(only.Split(','), "pass") >= 0) await Passage();
        RenderingServer.RenderLoopEnabled = true;
        Notes.Add("dir=" + _dir);
    }

    /// <summary>Runs a copy of the town ahead (at most 600 game seconds) for the first whole visit of the kind.</summary>
    private Visit Find(bool waits)
    {
        var c = TownSave.Load(TownSave.Save(T));
        int n = c.BoatCount;
        var v = new Visit[n];
        var phase = new BoatPhase[n];
        for (int i = 0; i < n; i++) { phase[i] = c.Boat(i).Phase; v[i] = new Visit { Slot = -1 }; }
        double t0 = c.Time;
        for (int k = 0; k < 1500 * TownRules.TickHz; k++)   // (round 6: boats take turns; a visit with a wait is longer)
        {
            c.Step();
            double now = c.Time;
            for (int i = 0; i < n; i++)
            {
                var b = c.Boat(i);
                if (b.Phase == phase[i]) continue;
                var was = phase[i];
                phase[i] = b.Phase;
                if (was == BoatPhase.Gone && b.Phase == BoatPhase.Arriving)
                {
                    v[i] = new Visit { Slot = now - t0 > 3 ? i : -1, Id = b.Id, Spawn = now, Wait = -1, Arrive2 = -1, Moor = -1, Leave = -1, Gone = -1 };
                    continue;
                }
                if (v[i].Slot < 0) continue;
                if (b.Phase == BoatPhase.Waiting) v[i].Wait = now;
                if (b.Phase == BoatPhase.Arriving && was == BoatPhase.Waiting) v[i].Arrive2 = now;
                if (b.Phase == BoatPhase.Moored) v[i].Moor = now;
                if (b.Phase == BoatPhase.Leaving) v[i].Leave = now;
                if (b.Phase == BoatPhase.Gone)
                {
                    v[i].Gone = now;
                    bool ok = waits ? v[i].Wait >= 0 && v[i].Moor >= 0 : v[i].Wait < 0 && v[i].Moor >= 0;
                    if (ok) return v[i];
                    v[i].Slot = -1;
                }
            }
        }
        return new Visit { Slot = -1 };
    }

    /// <summary>The twelve moments of a visit (game seconds).</summary>
    private static double[] Moments(Visit s)
    {
        double sp = s.Spawn, m = s.Moor, l = s.Leave, g = s.Gone;
        if (s.Wait < 0)
            return new[] { sp + 5, sp + (m - sp) * 0.55, m - 3.5, m - 1.5, m - 0.4, m + 1.5, m + (l - m) * 0.5, l - 0.3, l + 0.6, l + 1.4, l + 3.0, l + 7.0 };
        double w = s.Wait, a = s.Arrive2;
        return new[] { w - 3.5, w - 0.5, w + (a - w) * 0.5, a - 0.3, a + 0.5, a + 1.2, m - 0.3, m + 2.0, l - 0.3, l + 0.8, l + 2.5, l + 7.0 };
    }

    private async Task Film(string name, Visit s)
    {
        var m = Moments(s);
        double lead = m[0] - 4.0 - T.Time;
        Main.Driver.SetPaused(true);
        if (lead > 0) for (int k = 0; k < (int)(lead * TownRules.TickHz); k++) T.Step();
        Main.Driver.SetPaused(false);
        for (int k = 0; k < m.Length; k++)
        {
            // A long wait (a boat lying at the quay) is run at once up to four seconds before the moment, then frame by
            // frame (the drawing settles; the boats' course follows a jump of up to RiverBoats.MaxFollow step by step).
            if (m[k] - 4.0 - T.Time > 4.0)
            {
                Main.Driver.SetPaused(true);
                int skip = (int)((m[k] - 4.0 - T.Time) * TownRules.TickHz);
                for (int q = 0; q < skip; q++) T.Step();
                Main.Driver.SetPaused(false);
            }
            for (int f = 0; f < 60 * 400 && T.Time < m[k]; f++) await Frames(1);
            // The boat by its number: a saved and loaded copy (Find) may hold the boats in other slots.
            int slot = s.Slot;
            for (int q = 0; q < T.BoatCount; q++) if (T.Boat(q).Id == s.Id) slot = q;
            var b = T.Boat(slot);
            double from = s.Wait >= 0 ? s.Wait : s.Moor;
            string cap = $"{name} {k + 1}: t{T.Time - from:+0.0;-0.0}s {b.Phase} {b.Kind} {b.Loaded}/{b.Want} {b.Good}";
            System.IO.File.WriteAllText(System.IO.Path.Combine(_dir, "frames", $"boat-{name}-{k:00}.txt"), cap);
            Main.Driver.SetPaused(true);
            Main.Hud.ClearMessagesNow();
            Main.Rig.UserMoved = true;
            var sh = Main.Boats.Shown(slot);
            var at = new Vector3(sh.X * TownGround.Cell, 0, sh.Y * TownGround.Cell);
            // n6 round 10: the wait's normal view takes in what the boat waits for: the drawbridge and the quay above it
            var nat = at;
            if (name == "wait" && T.RiverPlan is { } rp)
            {
                double qc = (rp.BerthY[0] + rp.BerthY[1]) / 2;
                nat.Z = (float)(sh.Y + Math.Clamp((qc - sh.Y) / 2, -8.0, 8.0)) * TownGround.Cell;
            }
            Main.Rig.LookAt(nat, WorkStrips.NormalSize, instant: true);
            await Capture($"boat-{name}-normal", k);
            Main.Rig.LookAt(at, CloseSize, instant: true);
            await Capture($"boat-{name}-close", k);
            Main.Driver.SetPaused(false);
            GD.Print("BOAT frame " + cap);
        }
    }

    /// <summary>n6 round 10 (review r9 item 6): a barge in the drawbridge's passage with the leaf up, close up and at the
    /// normal view: passage-close.png, passage-normal.png in --out-dir.</summary>
    private async Task Passage()
    {
        var rp = T.RiverPlan!;
        double mid = rp.DrawRow + 0.5;
        int slot = -1;
        Main.Driver.SetPaused(true);
        for (int k = 0; k < 1500 * TownRules.TickHz && slot < 0; k++)
        {
            T.Step();
            for (int i = 0; i < T.BoatCount; i++)
            {
                var b = T.Boat(i);
                if (b.Phase == BoatPhase.Gone || b.Kind != BoatKind.Barge || T.DrawbridgeAngle < 1.19) continue;
                if (Math.Abs(b.Y - mid) < 0.3) slot = i;
            }
        }
        Main.Driver.SetPaused(false);
        if (slot < 0) { Check(false, "the strips: no barge met in the drawbridge's passage"); return; }
        await Frames(4);
        Main.Driver.SetPaused(true);
        Main.Hud.ClearMessagesNow();
        Main.Rig.UserMoved = true;
        var sh = Main.Boats.Shown(slot);
        var at = new Vector3(sh.X * TownGround.Cell, 0, sh.Y * TownGround.Cell);
        Main.Rig.LookAt(at, CloseSize, instant: true);
        await Capture("passage-close", -1);
        Main.Rig.LookAt(at, WorkStrips.NormalSize, instant: true);
        await Capture("passage-normal", -1);
        Main.Driver.SetPaused(false);
        GD.Print($"BOAT passage frame: boat {slot} at ({sh.X:0.00},{sh.Y:0.00}), leaf {Main.River.LiftShown:0.00}");
    }

    private async Task Capture(string name, int k)
    {
        RenderingServer.RenderLoopEnabled = true;
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        var sz = img.GetSize();
        var crop = img.GetRegion(new Rect2I(sz.X / 2 - 480, sz.Y / 2 - 270, 960, 540));
        crop.SavePng(k < 0 ? System.IO.Path.Combine(_dir, name + ".png") : System.IO.Path.Combine(_dir, "frames", $"{name}-{k:00}.png"));
        RenderingServer.RenderLoopEnabled = false;
    }
}
