using System;
using System.Threading.Tasks;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game.Tests;

/// <summary>
/// game-trades, the second age's trades (n7 step 3, trades2-build-sheet.md): a charter town rung into the second age with
/// the interface at the smallest canvas (1280 x 720 at 150 percent) and the pointer resting on the Trades card while the
/// bot plays until a fifth line opens (five lines do not fit there): the switch to the compact form waits until the
/// pointer leaves, then fades over frames. Then the bot until the pasture and the weaver's cottage are given, and at
/// 1920 x 1080: one line per open trade in the full form (six or seven: the porters only if the simulation opens them),
/// the card as tall as its lines; the new trades' hit areas, rings, tooltips and stepper; every villager in its trade's
/// head (a Helper in hair only); the villager's card the card's height with a cap per open trade. At the smallest canvas
/// again: the compact cells, their hit areas and a click on a cell's plus; the caps narrowed, never under 32 units.
/// Everything is read from the trades that are open, never from a fixed number.
/// </summary>
public partial class TradesTest
{
    private static readonly Trade[] NewTrades = { Trade.Wool, Trade.Cloth, Trade.Boat };
    private static readonly Vector2 SmallCanvas = new(1280f / 1.5f, 480);
    private const float SmallScale = 0.78f;

    private async Task SecondAge()
    {
        var hud = Main.Hud;
        var town = new Town(1);
        var bot = new TownBot(BotKind.Payback, 1);
        var ev = new System.Collections.Generic.List<TownEvent>();
        int ticks = 0;
        while (!town.HasCharter && ticks < 20 * 60 * 60 * 10) { town.Step(); bot.Act(town); ticks++; if (ticks % 600 == 0) town.DrainEvents(ev); }
        town.DrainEvents(ev);
        Check(town.HasCharter, "the bot reached the charter");
        Main.Driver.Adopt(town);
        FastForwarded();
        Main.Driver.SetSpeed(1);
        await Run(10);
        hud.Select(-1);
        hud.ForceCanvas(SmallCanvas, SmallScale);
        await Run(_fps / 2);
        Check(hud.TradesLinesOpen == 4 && !hud.TradesCompactForm, $"the first age's four lines fit the smallest canvas in the full form ({hud.TradesLinesOpen}, compact {hud.TradesCompactForm})");
        // The pointer rests on the card while the age is rung in: the landing opens the porters (five lines, which do not fit).
        var on = hud.TradesCardRect.GetCenter();
        TestInput.Motion(on); Input.WarpMouse(on);
        await Run(2);
        T.RingNextAge();
        await Run(_fps / 2);
        if (hud.AgePageOpen) { await Until(() => hud.AgePageClose.IsVisibleInTree(), 600, "the age page's close"); await Click(hud.AgePageClose.GetGlobalRect().GetCenter()); }
        await Until(() => !hud.AgePageOpen && !hud.PageTurning, 1200, "the age page closed");
        // The pointer rests on the card while the town plays on until a fifth line opens.
        on = hud.TradesCardRect.GetCenter();
        TestInput.Motion(on); Input.WarpMouse(on);
        await Run(2);
        bot.PlayOn = true;
        if (OpenLines() < 5)
        {
            Main.Driver.SetPaused(true);
            Main.Driver.RunBot(bot, t => OpenLines() >= 5, 20 * 60 * 60);
            FastForwarded();
            Main.Driver.SetPaused(false);
        }
        // Code review 1: while the change of form waits for the pointer nothing on the card changes (its lines, its height)
        // and it stays inside its room in every frame.
        var zs = new HudZones(SmallCanvas, SmallScale);
        float roomEnd = zs.Person.Position.Y + zs.PersonRoomPx + 1, h0 = hud.TradesCardRect.Size.Y, worstEnd = 0f;
        int waitFrames = 0;
        for (int k = 0; k < _fps / 2; k++)
        {
            await Frames(1); Sample();
            var r = hud.TradesCardRect;
            worstEnd = Math.Max(worstEnd, r.End.Y);
            if (hud.TradesFormWaiting) waitFrames++;
            Check(hud.TradesLinesOpen == 4 && Math.Abs(r.Size.Y - h0) < 0.5f, $"while the form waits the card keeps its lines and height ({hud.TradesLinesOpen} lines, {r.Size.Y} high, was {h0})");
        }
        Check(OpenLines() >= 5 && !hud.TradesCompactForm && hud.TradesFormWaiting && waitFrames >= _fps / 2 - 1, $"with the pointer on the card the form waits ({OpenLines()} open, {hud.TradesLinesOpen} on the card, compact {hud.TradesCompactForm}, waiting {hud.TradesFormWaiting})");
        var off = new Vector2(SmallCanvas.X / 2, SmallCanvas.Y / 2);
        TestInput.Motion(off); Input.WarpMouse(off);
        int frames = 0;
        float worst = 0f, last = -1f;
        for (int k = 0; k < _fps; k++)
        {
            await Frames(1);
            float a = hud.TradeLineAlpha(Trade.Water);
            if (hud.TradesFormSwitching) frames++;
            if (last >= 0) worst = Math.Max(worst, Math.Abs(a - last));
            last = a;
            worstEnd = Math.Max(worstEnd, hud.TradesCardRect.End.Y);
        }
        Check(worstEnd <= roomEnd, $"the card stays inside its room in every frame, waiting and changing ({worstEnd:0.0}, room ends {roomEnd:0.0})");
        Check(hud.TradesCompactForm && !hud.TradesFormSwitching && hud.TradesLinesOpen == OpenLines(), "the pointer gone, the card takes the compact form with the new line");
        Check(frames >= Math.Max(2, (int)(0.15f * _fps)) && worst <= 0.5f, $"the change of form fades over frames ({frames} frames, largest step {worst:0.00})");
        Check(hud.TradesRearrangeAlpha == 0f, $"the lines are rearranged at nothing shown (opacity {hud.TradesRearrangeAlpha})");
        Notes.Add($"waited={waitFrames} roomend={worstEnd:0}/{roomEnd:0}");
        _worstAlphaStep = Math.Max(_worstAlphaStep, worst);
        hud.ForceCanvas(null);
        await Run(4);
        // The bot until the pasture and the weaver's cottage are given.
        Main.Driver.SetPaused(true);
        Main.Driver.RunBot(bot, t => t.TradeOpen(Trade.Wool) && t.TradeOpen(Trade.Cloth), 20 * 60 * 60);
        FastForwarded();
        Check(T.TradeOpen(Trade.Wool) && T.TradeOpen(Trade.Cloth), "the bot opened the pasture and the weaver's cottage");
        Main.Driver.SetPaused(false);
        // Counts of at least two in the new trades through the calls, then handed back to the town.
        foreach (var t in NewTrades) if (T.TradeOpen(t) && T.TradeInfo(t).Members < 2) T.SetTradeCount(t, 2);
        T.SetTownFillsTrades(false); T.SetTownFillsTrades(true);
        await Run(_fps);
        await FullCard();
        await FiguresAge2();
        await Caps(false);
        await Compact();
    }

    private bool Open(Trade t) => t == Trade.None || T.TradeOpen(t);
    private int OpenLines() { int n = 0; foreach (var t in TownHud.TradeOrder) if (Open(t)) n++; return n; }

    private async Task FullCard()
    {
        var hud = Main.Hud; var vil = Main.Villagers;
        float s = hud.UiScale;
        var z = new HudZones(GetViewport().GetVisibleRect().Size, s);
        var tr = hud.TradesCardRect;
        int n = OpenLines();
        Check(n >= 6 && hud.TradesLinesOpen == n && !hud.TradesCompactForm, $"a line per open trade in the full form at 1920 x 1080 ({hud.TradesLinesOpen}, open {n}, compact {hud.TradesCompactForm})");
        Check(Near(tr.Position, z.Person.Position) && Math.Abs(tr.Size.Y - z.TradesCard(n).Size.Y) <= 1 && Math.Abs(tr.Size.Y - UiKit.U(s, HudZones.TradesFullUnits(n))) <= 1,
            $"the card as tall as its {n} lines ({tr} vs {z.TradesCard(n)})");
        float y = -1;
        foreach (var t in TownHud.TradeOrder)
        {
            var r = hud.TradeLineRect(t);
            if (!Open(t)) { Check(r.Size.X <= 0, $"{t}: no line while the trade is closed"); continue; }
            Check(r.Size.X > 0 && tr.Encloses(r) && r.Position.Y >= y - 0.5f, $"{t}: its line shows inside the card, below the one before ({r})");
            y = r.End.Y;
            if (t == Trade.None) continue;
            var mh = hud.TradeMinusHit(t); var ph = hud.TradePlusHit(t);
            Check(Size(mh, 40, 28, s) && Size(ph, 40, 28, s) && tr.Encloses(mh) && tr.Encloses(ph) && !mh.Intersects(ph), $"{t}: hit areas 40 x 28 inside the card ({mh}, {ph})");
        }
        // The shepherds' line hovered: its members ringed, its tooltip.
        var line = hud.TradeLineRect(Trade.Wool);
        var at = line.Position + new Vector2(line.Size.X * 0.3f, line.Size.Y / 2);
        TestInput.Motion(at); Input.WarpMouse(at);
        await Run(_fps);
        int shepherds = T.TradeInfo(Trade.Wool).Members;
        Check(hud.TradeHovered == (int)Trade.Wool && vil.TradeRingsFor == (int)Trade.Wool && vil.TradeRingsDrawn == Math.Min(shepherds, vil.Drawn), $"hovering the Shepherds' line rings them ({vil.TradeRingsDrawn} of {shepherds})");
        Check(vil.TradeRingStrawPx >= 2f && vil.TradeRingInkPx >= 0.99f, $"the rings at least 2 px of straw with an ink line ({vil.TradeRingStrawPx:0.0} + {vil.TradeRingInkPx:0.0} px)");
        Notes.Add($"ring1080={vil.TradeRingStrawPx:0.0}+{vil.TradeRingInkPx:0.0}px");
        Check(hud.TipText.StartsWith("Shepherds bring in the wool.") && hud.TipText.Contains("Members " + shepherds), $"the Shepherds' tooltip ('{hud.TipText}')");
        if (Open(Trade.Boat))
        {
            line = hud.TradeLineRect(Trade.Boat);
            at = line.Position + new Vector2(line.Size.X * 0.3f, line.Size.Y / 2);
            TestInput.Motion(at); Input.WarpMouse(at);
            await Run(_fps);
            Check(hud.TipText.StartsWith("Porters carry grain and flour to the boats.") && !hud.TipText.Contains("Work places 0"), $"the Porters' tooltip ('{hud.TipText}')");
        }
        // Plus on the weavers: one more, the count bold, a villager in the stocking cap.
        var before = new Trade[T.VillagerCount];
        for (int i = 0; i < before.Length; i++) before[i] = T.Villager(i).Trade;
        int weavers = T.TradeInfo(Trade.Cloth).Members;
        Check(hud.TradePlusEnabled(Trade.Cloth), "plus can take someone for the weavers");
        await Click(hud.TradePlusHit(Trade.Cloth).GetCenter());
        await Run(_fps / 2);
        Check(T.TradeInfo(Trade.Cloth).Members == weavers + 1 && hud.TradeCountText(Trade.Cloth) == (weavers + 1).ToString() && hud.TradeCountBold(Trade.Cloth), $"plus: one more weaver, bold ('{hud.TradeCountText(Trade.Cloth)}')");
        int moved = -1;
        for (int i = 0; i < before.Length; i++) if (T.Villager(i).Trade != before[i]) moved = i;
        Check(moved >= 0 && vil.HeadShown(moved) == TownVillagers.HeadOf(moved, Trade.Cloth), $"villager {moved} wears the weaver's cap");
        await Click(hud.TradeMinusHit(Trade.Cloth).GetCenter());
        await Run(_fps / 2);
        Check(T.TradeInfo(Trade.Cloth).Members == weavers, "minus: one weaver fewer");
        T.SetTownFillsTrades(false); T.SetTownFillsTrades(true);
        TestInput.Motion(new Vector2(960, 700)); Input.WarpMouse(new Vector2(960, 700));
        await Run(_fps / 2);
    }

    private async Task FiguresAge2()
    {
        var vil = Main.Villagers;
        int n = Math.Min(T.VillagerCount, TownVillagers.Capacity);
        var open = new System.Collections.Generic.List<Trade>();
        for (int k = 0; k < Town.TradeCount; k++) if (Open((Trade)k)) open.Add((Trade)k);
        for (int i = 0; i < n; i++) T.SetVillagerTrade(i, open[i % open.Count]);
        await Run((int)(_fps * 0.6f));
        int wrong = 0;
        for (int i = 0; i < n; i++) if (vil.HeadShown(i) != TownVillagers.HeadOf(i, T.Villager(i).Trade) || vil.HeadScale(i) < 0.999f) wrong++;
        Check(wrong == 0, $"every villager wears its trade's head in the second age ({wrong} of {n} not)");
        foreach (var t in NewTrades)
        {
            if (!Open(t)) continue;
            int k = TownVillagers.HeadOf(0, t);
            Check(!TownVillagers.IsHelperHead(k) && TownVillagers.HeadModels[k] != "villager" && vil.HeadsDrawn(k) > 0, $"{t}: its own headwear is drawn ({TownVillagers.HeadModels[k]}, {vil.HeadsDrawn(k)})");
        }
        // A change into a new trade's head: over several frames, never in one.
        int who = 1;
        var from = T.Villager(who).Trade;
        var to = from == Trade.Cloth ? Trade.Wool : Trade.Cloth;
        T.SetVillagerTrade(who, to);
        int frames = 0;
        for (int k = 0; k < _fps; k++) { await Frames(1); Sample(); if (vil.HeadScale(who) < 0.999f) frames++; }
        Check(vil.HeadShown(who) == TownVillagers.HeadOf(who, to) && frames >= Math.Max(2, (int)(0.2f * _fps)), $"a change into the {to} head lasts ({frames} frames)");
        for (int i = 0; i < n; i++) T.GiveVillagerBackToTown(i);
        await Run(_fps / 2);
    }

    /// <summary>The villager's card with a cap per open trade: inside the card, apart, at least 32 units wide.</summary>
    private async Task Caps(bool small)
    {
        var hud = Main.Hud;
        float s = hud.UiScale;
        int who = 3;
        hud.Select(who);
        await Run(_fps / 2);
        var card = hud.PersonCardRect;
        Check(Math.Abs(card.Size.Y - hud.TradesCardTargetH) <= 1, $"the villager's card takes the Trades card's height ({card.Size.Y} vs {hud.TradesCardTargetH})");
        Rect2 prev = default;
        int caps = 0;
        foreach (var t in TownHud.TradeOrder)
        {
            var r = hud.TradeCapRect(t);
            if (!Open(t)) { Check(r.Size.X <= 0, $"cap {t}: none while the trade is closed"); continue; }
            caps++;
            Check(r.Size.X >= UiKit.U(s, TownHud.TradeCapMinW) - 0.5f && card.Encloses(r) && (prev.Size.X == 0 || r.Position.X >= prev.End.X), $"cap {t} inside the card, after the one before, at least 32 units ({r})");
            prev = r;
        }
        bool fits = UiKit.U(s, TownHud.TradeCapsX) + caps * UiKit.U(s, TownHud.TradeCapW) + (caps - 1) * UiKit.U(s, TownHud.TradeCapGap) <= card.Size.X - UiKit.U(s, 12);
        Check(hud.TradeCapsLabelShown == fits, $"{caps} caps: the word Trade shows only where they fit after it (shown {hud.TradeCapsLabelShown}, fits {fits})");
        // Review items 8 and 9: a cap's tooltip says what the trade does and what a click does; the hovered cap is not
        // drawn as the current one.
        var other = T.Villager(who).Trade == Trade.Cloth ? Trade.Wool : Trade.Cloth;
        var oc = hud.TradeCapRect(other).GetCenter();
        TestInput.Motion(oc); Input.WarpMouse(oc);
        await Run(_fps);
        string name = T.VillagerName(who);
        Check(hud.TipText.StartsWith(other == Trade.Cloth ? "Weaver: makes the cloth." : "Shepherd: brings in the wool.") && hud.TipText.Contains("Click to make " + name), $"the cap's tooltip says what the trade does and what a click does ('{hud.TipText}')");
        Check(hud.TradeCapLook(other) == 1 && hud.TradeCapLook(T.Villager(who).Trade) == 2, "the hovered cap is drawn hovered, the current one current");
        var cc = hud.TradeCapRect(T.Villager(who).Trade).GetCenter();
        TestInput.Motion(cc); Input.WarpMouse(cc);
        await Run(_fps);
        Check(hud.TipText.Contains(name + "'s trade, chosen by"), $"the current cap's tooltip says whose choice it is ('{hud.TipText}')");
        // A click on the last new trade's cap sets it; again hands the villager back.
        var last = Open(Trade.Boat) ? Trade.Boat : Trade.Cloth;
        if (T.Villager(who).Trade == last) last = Trade.Wool;
        await Click(hud.TradeCapRect(last).GetCenter());
        await Run(_fps / 2);
        Check(T.Villager(who).Trade == last && T.Villager(who).TradeByPlayer && hud.TradeCapCurrent(last), $"a click on the {last} cap sets it ({T.Villager(who).Trade})");
        Check(hud.PersonCardText.StartsWith(T.VillagerName(who) + " · " + (last == Trade.Boat ? "Porter" : last == Trade.Cloth ? "Weaver" : "Shepherd")), $"the title says it ('{hud.PersonCardText}')");
        await Click(hud.TradeCapRect(last).GetCenter());
        await Run(_fps / 4);
        Check(!T.Villager(who).TradeByPlayer, "a click on the current cap gives it back to the town");
        Notes.Add($"caps{(small ? "-small" : "")}={caps}x{hud.TradeCapWidthPx / s:0}u");
        hud.Select(-1);
        await Run(_fps / 2);
    }

    private async Task Compact()
    {
        var hud = Main.Hud;
        hud.ForceCanvas(SmallCanvas, SmallScale);
        await Run(_fps / 2);
        float s = hud.UiScale;
        var z = new HudZones(SmallCanvas, SmallScale);
        var tr = hud.TradesCardRect;
        int n = OpenLines();
        Check(hud.TradesCompactForm && Math.Abs(tr.Size.Y - z.TradesCard(n).Size.Y) <= 1 && tr.Size.Y <= z.PersonRoomPx, $"the compact card of {n} cells fits its room ({tr}, room {z.PersonRoomPx})");
        var hits = new System.Collections.Generic.List<Rect2>();
        foreach (var t in TownHud.TradeOrder)
        {
            if (!Open(t)) continue;
            var cell = hud.TradeLineRect(t);
            Check(cell.Size.X > 0 && tr.Encloses(cell) && hud.TradeCountText(t).Length > 0, $"{t}: its cell inside the card with its count ({cell})");
            if (t == Trade.None) continue;
            var mh = hud.TradeMinusHit(t); var ph = hud.TradePlusHit(t);
            Check(Size(mh, 40, 28, s) && Size(ph, 40, 28, s) && cell.Grow(1).Encloses(mh) && cell.Grow(1).Encloses(ph), $"{t}: hit areas 40 x 28 inside the cell ({mh}, {ph}, cell {cell})");
            foreach (var h in hits) Check(!h.Grow(-0.5f).Intersects(mh.Grow(-0.5f)) && !h.Grow(-0.5f).Intersects(ph.Grow(-0.5f)), $"{t}: no hit area overlaps another");
            hits.Add(mh); hits.Add(ph);
        }
        // A cell's tooltip names the trade (no name in the cell).
        var c = hud.TradeLineRect(Trade.Cloth);
        var at = c.Position + new Vector2(UiKit.U(s, 12), c.Size.Y / 2);
        TestInput.Motion(at); Input.WarpMouse(at);
        await Run(_fps);
        Check(hud.TipText.StartsWith("Weavers make the cloth."), $"the cell's tooltip names it ('{hud.TipText}')");
        Check(Main.Villagers.TradeRingStrawPx >= 2f && Main.Villagers.TradeRingInkPx >= 0.99f, $"at 150 the rings at least 2 px of straw with an ink line ({Main.Villagers.TradeRingStrawPx:0.0} + {Main.Villagers.TradeRingInkPx:0.0} px)");
        Notes.Add($"ring150={Main.Villagers.TradeRingStrawPx:0.0}px");
        // Review item 10: the tooltip whole on the screen and the top layer (opaque, nothing drawn over it).
        Check(new Rect2(Vector2.Zero, SmallCanvas).Grow(0.5f).Encloses(hud.TipShownRect) && hud.TipShownRect.Size.X > 0, $"the tooltip is whole on the screen ({hud.TipShownRect})");
        Check(hud.TipIsTopLayer, "the tooltip is opaque and drawn above everything else");
        int shepherds = T.TradeInfo(Trade.Wool).Members;
        await Click(hud.TradePlusHit(Trade.Wool).GetCenter());
        await Run(_fps / 2);
        Check(T.TradeInfo(Trade.Wool).Members == shepherds + 1 && hud.TradeCountBold(Trade.Wool), $"a click on a cell's plus adds a shepherd ({T.TradeInfo(Trade.Wool).Members}, was {shepherds})");
        T.SetTownFillsTrades(false); T.SetTownFillsTrades(true);
        TestInput.Motion(new Vector2(SmallCanvas.X / 2, SmallCanvas.Y / 2)); Input.WarpMouse(new Vector2(SmallCanvas.X / 2, SmallCanvas.Y / 2));
        await Run(_fps / 2);
        await Caps(true);
        hud.ForceCanvas(null);
        await Run(_fps / 2);
    }
}
