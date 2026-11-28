using System;
using System.Threading.Tasks;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game.Tests;

/// <summary>
/// n6 round 10 (boats-review-r9 item 9): the harbour pool as the game draws it, on the maps that have one. For each seed
/// (--seeds=1,3,6,9) a real town (the payback bot) is played to its charter, the second age rung in and played on until
/// the landing is given, then held: one frame at the normal view (<see cref="WorkStrips.NormalSize"/>) centred on the
/// quay, one on post 0, as tools/boat-strips.sh renders (run under xvfb, Mobile renderer, 1920 x 1080):
/// --out-dir/pool-seedN-quay.png, pool-seedN-post.png (the middle 960 x 540 at real pixels).
/// </summary>
public partial class PoolPictures : TownTestBase
{
    protected override string Marker => "POOL PICTURES PASS";
    protected override Vector2I WindowSize => GetWindow().Size;
    private string _dir = "";

    protected override async Task Run()
    {
        _dir = ProjectSettings.GlobalizePath("res://../build/n6/pool");
        string seeds = "1,3,6,9";
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--out-dir=")) _dir = a.Substring(10);
            if (a.StartsWith("--seeds=")) seeds = a.Substring(8);
        }
        System.IO.Directory.CreateDirectory(_dir);
        RenderingServer.RenderLoopEnabled = false;
        foreach (var sd in seeds.Split(','))
        {
            int seed = int.Parse(sd);
            var town = new Town(seed);
            var bot = new TownBot(BotKind.Payback, seed);
            var ev = new System.Collections.Generic.List<TownEvent>();
            int ticks = 0;
            while (!town.CanRingNextAge && ticks < 20 * 60 * 60 * 10) { town.Step(); bot.Act(town); ticks++; if (ticks % 600 == 0) town.DrainEvents(ev); }
            town.DrainEvents(ev);
            Check(town.CanRingNextAge, $"seed {seed}: the bot reached the charter");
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
            var rp = T.RiverPlan!;
            Main.Driver.RunBot(bot, t => t.RiverPlotGiven(rp.PlotOf(RiverPlotKind.Landing).Id) && t.CrossingExists(RiverLinkKind.Drawbridge), 60 * 60 * TownRules.TickHz);
            Main.Driver.Advance(20);
            Main.Driver.SetSpeed(1);
            Main.Driver.SetPaused(false);
            await Frames(240);   // (the pool eases in, the quay rises)
            int pool = 0;
            for (int y = 0; y < rp.Pool.Length; y++) if (rp.Pool[y] != 0) pool++;
            Main.Driver.SetPaused(true);
            Main.Hud.ClearMessagesNow();
            Main.Rig.UserMoved = true;
            double qc = (rp.BerthY[0] + rp.BerthY[1]) / 2;
            Town.PlacePose(rp, Town.PlacePost0, 1, out double px, out double py, out _, out _);
            var quay = new Vector3((float)Town.EastAt(rp, qc) * TownGround.Cell - 2f, 0, (float)qc * TownGround.Cell);
            Main.Rig.LookAt(quay, WorkStrips.NormalSize, instant: true);
            await Capture($"pool-seed{seed}-quay");
            Main.Rig.LookAt(new Vector3((float)px * TownGround.Cell, 0, (float)py * TownGround.Cell), WorkStrips.NormalSize, instant: true);
            await Capture($"pool-seed{seed}-post");
            Main.Driver.SetPaused(false);
            GD.Print($"POOL seed {seed}: {pool} pool cells, quay row {qc:0.0}, post 0 row {py:0.0}, drawn pool {Main.Ground.PoolShown:0.00}");
        }
        RenderingServer.RenderLoopEnabled = true;
        Notes.Add("dir=" + _dir);
    }

    private async Task Capture(string name)
    {
        RenderingServer.RenderLoopEnabled = true;
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        var sz = img.GetSize();
        img.GetRegion(new Rect2I(sz.X / 2 - 480, sz.Y / 2 - 270, 960, 540)).SavePng(System.IO.Path.Combine(_dir, name + ".png"));
        RenderingServer.RenderLoopEnabled = false;
    }
}
