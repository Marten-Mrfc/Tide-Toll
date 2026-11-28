using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game.Tests;

/// <summary>
/// n7 step 3 (trades2-build-sheet.md "The interface"): the Trades card's rules on every canvas. The card (and the
/// villager's card in its place) is the height its form gives for the lines open, in the form the canvas asks for
/// (full when it fits its room above the bell and the tide, else compact); it ends inside that room; its lines or cells
/// lie inside it apart from one another, each pill's hit area inside its line or cell and apart from every other.
/// </summary>
public static partial class LayoutRules
{
    private static TownHud hud(Control c)
    {
        for (Node? n = c; n != null; n = n.GetParent()) if (n is TownHud h) return h;
        throw new InvalidOperationException("no TownHud above " + c.Name);
    }

    public static Rect2 TradesZone(HudZones z, TownHud h) =>
        new(z.Person.Position, z.Person.Size.X, z.TradesCardPx(h.TradesLinesOpen, h.TradesCompactForm));

    public static void CheckTrades(TownHud h, Town town, HudZones z, string id, string canvas, FailFn fail, ref int checks)
    {
        var card = h.GetNode<Control>("Root/Trades");
        var person = h.GetNode<Control>("Root/Person");
        // Code review 3: the lines expected are counted from the town, not read from the card under test (only while a
        // change of form waits for the pointer, or runs, may the card still show the lines before it).
        int lines = TownHud.TradesOpenNow(town);
        checks++;
        if (!h.TradesFormWaiting && !h.TradesFormSwitching && h.TradesLinesOpen != lines)
            fail("T-lines", id, canvas, $"the card shows {h.TradesLinesOpen} lines, the town has {lines} open (the Helpers included)");
        checks++;
        if (!h.TradesFormWaiting && !h.TradesFormSwitching && h.TradesCompactForm != z.TradesCompact(lines))
            fail("T-form", id, canvas, $"{lines} lines in the {(h.TradesCompactForm ? "compact" : "full")} form; the room ({z.PersonRoomPx} px) asks for the other");
        checks++;
        if (card.Position.Y + card.Size.Y > z.Person.Position.Y + z.PersonRoomPx + 1)
            fail("T-room", id, canvas, $"the card ends at {card.Position.Y + card.Size.Y}, its room at {z.Person.Position.Y + z.PersonRoomPx}");
        checks++;
        if (Math.Abs(person.Size.Y - card.Size.Y) > 1) fail("T-same", id, canvas, $"the villager's card {person.Size.Y} high, the Trades card {card.Size.Y}");
        if (Shows(person) && h.SelectedVillager >= 0)
        {
            // The caps: inside the card, in a row apart, never under 32 units; the word "Trade" only where they fit after it.
            var pr = person.GetGlobalRect();
            Rect2 prev = default;
            foreach (var t in TownHud.TradeOrder)
            {
                var r = h.TradeCapRect(t);
                if (r.Size.X <= 0) continue;
                checks++;
                if (!pr.Grow(1).Encloses(r) || r.Size.X < UiKit.U(z.S, TownHud.TradeCapMinW) - 0.5f || (prev.Size.X > 0 && r.Position.X < prev.End.X))
                    fail("T-caps", id, canvas, $"cap {t} {r} (card {pr}, cap before {prev})");
                prev = r;
            }
            var label = person.GetNodeOrNull<Control>("TradeLabel");
            checks++;
            if (label != null && Shows(label) && prev.Size.X > 0 && label.GetGlobalRect().Intersects(h.TradeCapRect(TownHud.TradeOrder[0]).Size.X > 0 ? h.TradeCapRect(TownHud.TradeOrder[0]) : prev))
                fail("T-caps", id, canvas, "the word Trade under a cap");
        }
        if (!Shows(card)) return;
        var cr = card.GetGlobalRect();
        Span<Rect2> hits = stackalloc Rect2[2 * TownHud.TradeLines];
        Span<Rect2> rows = stackalloc Rect2[TownHud.TradeLines];
        int nh = 0, nr = 0;
        foreach (var t in TownHud.TradeOrder)
        {
            var r = h.TradeLineRect(t);
            if (r.Size.X <= 0) continue;
            checks++;
            if (!cr.Grow(1).Encloses(r)) fail("T-line", id, canvas, $"{t}'s line {r} leaves the card {cr}");
            for (int k = 0; k < nr; k++) { checks++; if (rows[k].Grow(-1).Intersects(r.Grow(-1))) fail("T-line", id, canvas, $"{t}'s line {r} overlaps another {rows[k]}"); }
            rows[nr++] = r;
            // Code review 7: the count's figures stand clear of both pills (at least 3 units).
            if (card.GetNodeOrNull<Label>("Line" + TownHud.TradeNames[(int)t] + "/Count") is { } cnt && cnt.Text.Length > 0 && t != Trade.None)
            {
                var f = cnt.GetThemeFont("font"); int px = cnt.GetThemeFontSize("font_size");
                var cr2 = cnt.GetGlobalRect();
                float tw = f.GetStringSize(cnt.Text, HorizontalAlignment.Left, -1, px).X;
                float x0 = cr2.End.X - tw, gap = UiKit.U(z.S, 3) - 0.5f;
                var mp = h.TradeMinusPill(t); var pp = h.TradePlusPill(t);
                checks++;
                if (x0 - mp.End.X < gap || pp.Position.X - cr2.End.X < gap)
                    fail("T-count", id, canvas, $"{t}: the count '{cnt.Text}' {x0:0}..{cr2.End.X:0} stands against a pill (minus ends {mp.End.X:0}, plus starts {pp.Position.X:0})");
            }
            if (t == Trade.None) continue;
            foreach (var hr in new[] { h.TradeMinusHit(t), h.TradePlusHit(t) })
            {
                if (hr.Size.X <= 0) continue;
                checks++;
                if (!r.Grow(1).Encloses(hr)) fail("T-hit", id, canvas, $"{t}: a hit area {hr} leaves its line {r}");
                for (int k = 0; k < nh; k++) { checks++; if (hits[k].Grow(-0.5f).Intersects(hr.Grow(-0.5f))) fail("T-hit", id, canvas, $"{t}: hit area {hr} overlaps {hits[k]}"); }
                hits[nh++] = hr;
            }
        }
    }
}
