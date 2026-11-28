using System;
using System.Threading.Tasks;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game.Tests;

/// <summary>
/// n7 step 3 pictures (--age2; tools/trades-shots.sh --age2): a charter town (seed 1, the payback bot) rung into the
/// second age, then the bot until the pasture and the weaver's cottage are given and a little after, with the town's own
/// mix (no count set by hand; every first hint marked seen). The left column with the Trades card (the full card with
/// six trades, or the compact card where the canvas asks for it), a line hovered (its members ringed, whole window), its
/// tooltip, the villager's card with seven caps and a cap's tooltip; a second-age street at the play view "before" (the
/// three new trades in a Helper's hair, as the names commit drew them) and "after" (their headwear) at two moments
/// (--street-minutes=A,B of the second age). JPEG, quality 88.
/// </summary>
public partial class TradesShots
{
    private async Task Age2(int[] minutes)
    {
        var town = new Town(1);
        var bot = new TownBot(BotKind.Payback, 1);
        var ev = new System.Collections.Generic.List<TownEvent>();
        int ticks = 0;
        while (!town.HasCharter && ticks < 20 * 60 * 60 * 10) { town.Step(); bot.Act(town); ticks++; if (ticks % 600 == 0) town.DrainEvents(ev); }
        Check(town.HasCharter, "the bot reached the charter");
        GD.Print($"TRADES SHOTS age2: charter at tick {ticks}");
        for (int h = 0; h < TownHud.FirstHints.Length; h++) Settings.GameSettings.Current?.SetHintSeen(h);
        Main.Driver.Adopt(town);
        await Frames(10);
        var hud = Main.Hud;
        // Rung in by its key (as a player does; the page turns over the town, then the age's page opens).
        await Key(Godot.Key.N);
        GD.Print($"TRADES SHOTS age2: key rang in {T.NextAgeRung}, turning {hud.PageTurning}");
        int fr = 0;
        for (; fr < 900 && !hud.AgePageOpen; fr++) await Frames(1);
        GD.Print($"TRADES SHOTS age2: page open {hud.AgePageOpen} after {fr} frames");
        if (hud.AgePageOpen) { await Frames(30); await Click(GetViewport().GetFinalTransform() * hud.AgePageClose.GetGlobalRect().GetCenter()); }
        for (int k = 0; k < 600 && (hud.AgePageOpen || hud.PageTurning); k++) await Frames(1);
        GD.Print($"TRADES SHOTS age2: rung in, page open {hud.AgePageOpen}");
        bot.PlayOn = true;
        Main.Driver.SetPaused(true);
        long t0 = T.Tick;
        Main.Driver.RunBot(bot, t => t.TradeOpen(Trade.Wool) && t.TradeOpen(Trade.Cloth) && t.Tick - t0 >= minutes[0] * 60L * TownRules.TickHz, 20 * 60 * 60);
        Check(T.TradeOpen(Trade.Wool) && T.TradeOpen(Trade.Cloth), "the pasture and the weaver's cottage are given");
        GD.Print($"TRADES SHOTS age2: {Mix()}");
        Main.Driver.SetSpeed(1);
        Main.Driver.SetPaused(false);
        await Frames(60);
        Main.Driver.SetPaused(true);
        Park();
        await Frames(20);
        string mix = Mix();
        Save2("t2-card-whole", Shot());
        Column2("t2-card");
        // The porters' line hovered: the band, its members ringed on the map; then the line's tooltip.
        var line = hud.TradeLineRect(Trade.Boat);
        Point(line.Position + new Vector2(UiKit.U(hud.UiScale, 12), line.Size.Y / 2));
        await Frames(8);
        Save2("t2-hover-whole", Shot());
        await Frames(26);
        Column2("t2-tip", 2);
        // The villager's card with seven caps, then a cap's tooltip (the porter's).
        int who = Clearest(Main.Villagers);
        Check(who >= 0, "a villager to click");
        await Click(GetViewport().GetFinalTransform() * Main.Villagers.ScreenOf(Main.Rig, who));
        Park();
        await Frames(30);
        Check(hud.SelectedVillager == who, $"selected (got {hud.SelectedVillager})");
        Column2("t2-villager");
        Point(hud.TradeCapRect(Trade.Wool).GetCenter());
        await Frames(26);
        Column2("t2-cap-tip", 2);
        hud.Select(-1);
        Park();
        await Frames(30);
        await Street2("a");
        Notes.Add($"age2 {mix} compact={hud.TradesCompactForm} who={who}");
        if (minutes.Length > 1 && minutes[1] > minutes[0])
        {
            // The second moment: that many minutes after the first (the first waits for the pasture and the weaver's too).
            long t1 = T.Tick;
            Main.Driver.RunBot(bot, t => t.Tick - t1 >= (minutes[1] - minutes[0]) * 60L * TownRules.TickHz, 20 * 60 * 60);
            Main.Driver.SetPaused(false);
            await Frames(60);
            await Street2("b");
            Notes.Add($"moment b {Mix()}");
        }
    }

    private string Mix()
    {
        var sb = new System.Text.StringBuilder($"level={T.Level} minute={(T.Tick / (60.0 * TownRules.TickHz)):0}");
        for (int k = 0; k < Town.TradeCount; k++) sb.Append(' ').Append(TownHud.TradeOne[k]).Append('=').Append(T.TradeInfo((Trade)k).Members);
        GD.Print("TRADES SHOTS mix " + sb);
        return sb.ToString();
    }

    /// <summary>The busiest street at the play view: "before" (the new trades in a Helper's hair) and "after".</summary>
    private async Task Street2(string moment)
    {
        Main.Driver.SetPaused(true);
        Park();
        var vil = Main.Villagers; var t = T; int n = t.VillagerCount;
        var at = Busiest(vil);
        Main.Rig.UserMoved = true;
        Main.Rig.LookAt(at, 46f, instant: true);
        await Frames(10);
        var keep = new Trade[n];
        var mine = new bool[n];
        for (int i = 0; i < n; i++) { keep[i] = t.Villager(i).Trade; mine[i] = t.Villager(i).TradeByPlayer; }
        for (int i = 0; i < n; i++) if ((int)keep[i] >= Town.FirstAgeTrades) t.SetVillagerTrade(i, Trade.None);
        await Frames(26);
        Crop2($"t2-street-{moment}-before", Main.Rig.LocalToScreen(at), 960, 540);
        Crop2($"t2-street-{moment}-before-close", Main.Rig.LocalToScreen(at), 480, 270, 2);
        for (int i = 0; i < n; i++) if ((int)keep[i] >= Town.FirstAgeTrades) t.SetVillagerTrade(i, keep[i]);
        for (int i = 0; i < n; i++) if (!mine[i] && t.Villager(i).TradeByPlayer) t.GiveVillagerBackToTown(i);
        await Frames(26);
        Crop2($"t2-street-{moment}-after", Main.Rig.LocalToScreen(at), 960, 540);
        Crop2($"t2-street-{moment}-after-close", Main.Rig.LocalToScreen(at), 480, 270, 2);
        // The carriers and porters in view, for the report (the pair the asset builder named hardest).
        int carriers = 0, porters = 0;
        for (int i = 0; i < Math.Min(n, TownVillagers.Capacity); i++)
        {
            if (vil.FeetLocal(i).DistanceTo(at) > 8 * TownGround.Cell) continue;
            if (t.Villager(i).Trade == Trade.Water) carriers++;
            if (t.Villager(i).Trade == Trade.Boat) porters++;
        }
        GD.Print($"TRADES SHOTS street {moment}: carriers {carriers}, porters {porters} within 8 cells of the middle");
        // A carrier and a porter at true size, each the one nearest the street's middle, cropped and drawn 3 x (the
        // pair the asset builder named hardest to tell apart).
        foreach (var (tr, nm) in new[] { (Trade.Water, "carrier"), (Trade.Boat, "porter") })
        {
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < Math.Min(n, TownVillagers.Capacity); i++)
            {
                if (t.Villager(i).Trade != tr) continue;
                var sp = vil.ScreenOf(Main.Rig, i);
                if (!GetViewport().GetVisibleRect().Grow(-80).HasPoint(sp) || Main.Hud.OverInterface(sp)) continue;
                float d = vil.FeetLocal(i).DistanceTo(at);
                if (d < bd) { bd = d; best = i; }
            }
            if (best >= 0) Crop2($"t2-street-{moment}-{nm}", vil.ScreenOf(Main.Rig, best), 160, 90, 3);
        }
    }

    private void Column2(string name, int scale = 1)
    {
        var hud = Main.Hud;
        var z = new HudZones(GetViewport().GetVisibleRect().Size, hud.UiScale);
        var p = z.Person;
        var r = GetViewport().GetFinalTransform() * new Rect2(0, p.Position.Y - z.P(120), p.End.X + z.P(340), hud.TradesCardTargetH + z.P(200));
        var img = Shot();
        var ri = new Rect2I((Vector2I)r.Position, (Vector2I)r.Size).Intersection(new Rect2I(Vector2I.Zero, img.GetSize()));
        var c = img.GetRegion(ri);
        if (scale > 1) c.Resize(c.GetWidth() * scale, c.GetHeight() * scale, Image.Interpolation.Nearest);
        Save2(name, c);
    }

    private void Crop2(string name, Vector2 centre, int w, int h, int scale = 1)
    {
        var img = Shot();
        var sz = img.GetSize();
        centre = GetViewport().GetFinalTransform() * centre;
        w = Math.Min(w, sz.X); h = Math.Min(h, sz.Y);
        int x = Math.Clamp((int)centre.X - w / 2, 0, sz.X - w), y = Math.Clamp((int)centre.Y - h / 2, 0, sz.Y - h);
        var c = img.GetRegion(new Rect2I(x, y, w, h));
        if (scale > 1) c.Resize(w * scale, h * scale, Image.Interpolation.Nearest);
        Save2(name, c);
    }

    private void Save2(string name, Image img) => img.SaveJpg(System.IO.Path.Combine(_dir, $"{name}-{_tag}.jpg"), 0.88f);
}
