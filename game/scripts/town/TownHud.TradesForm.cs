using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// n7 step 3 (trades2-build-sheet.md "The interface"): the Trades card's two forms and its lines' places. Full: one line
/// per open trade and the Helpers last, the card as tall as its lines (HudZones.TradesFullUnits), growing downward as
/// trades open; compact where the full card does not fit its room (HudZones.TradesCompact): two columns of cells, row
/// by row, the Helpers' cell last. The form is chosen when the card is built (a new canvas or interface size) and when
/// the number of open trades changes, never while the pointer is on the card (it waits until the pointer leaves). A
/// change of form fades the lines out and in over 0.2 s (rearranged at the middle, when they do not show); the card's
/// height eases over 0.2 s; a line that opens fades in and the others slide to their new places over 0.2 s. The
/// villager's card always takes the Trades card's height.
/// </summary>
public partial class TownHud
{
    private int _tOpen;
    private bool _tCompact, _tWantCompact;
    private float _formT = -1f, _formA = 1f;
    private float _tH, _tHFrom, _tHTo, _tHT = -1f;

    /// <summary>The form now (tests), the lines open (the Helpers' included), whether a change of form is under way or
    /// waiting for the pointer to leave, and the height the card is going to (pixels).</summary>
    public bool TradesCompactForm => _tCompact;
    public int TradesLinesOpen => _tOpen;
    public bool TradesFormSwitching => _formT >= 0f;
    public bool TradesFormWaiting => _formT < 0f && _tWantCompact != _tCompact;
    public float TradesCardTargetH => _tHTo;
    /// <summary>Opacity of a line now (its own fade times the form's), for tests.</summary>
    public float TradeLineAlpha(Trade t) => LineOf(t) is { } l && l.Row.Visible ? l.A * _formA : 0f;

    /// <summary>game-layout's worst case: every line and cap shown whether its trade is open or not (the simulation may
    /// leave a trade closed for good, e.g. the porters'; the forms must still be proven for seven). Tests only.</summary>
    public static bool ShowEveryTrade;

    /// <summary>Whether a trade has its line and its cap: the Helpers always, a trade while it is open.</summary>
    private static bool TradeListed(Town t, Trade tr) => tr == Trade.None || ShowEveryTrade || t.TradeOpen(tr);

    private static int TradesOpenNow(Town t)
    {
        int n = 0;
        foreach (var tr in TradeOrder) if (TradeListed(t, tr)) n++;
        return n;
    }

    private void BuildTradesForm()
    {
        var t = _drv.Town;
        _tOpen = TradesOpenNow(t);
        _tCompact = _tWantCompact = Zones.TradesCompact(_tOpen);
        _formT = -1f; _formA = 1f;
        foreach (var l in _tLines) { l.Arrange(_tCompact); l.Placed = false; }
        _tH = _tHFrom = _tHTo = Zones.TradesCardPx(_tOpen, _tCompact); _tHT = -1f;
        SetTradesHeights();
        TradesPlace(t, true, 0f);
    }

    /// <summary>The place of the line in slot <paramref name="slot"/> (0 the first open trade) in the form now.</summary>
    private Vector2 TradeSlot(int slot)
    {
        int inset = UiKit.U(_s, 4);
        if (!_tCompact) return new Vector2(inset, UiKit.U(_s, TradeLineTop + TradeLineH * slot));
        int cw = ((int)_trades.Size.X - 2 * inset) / 2;
        return new Vector2(inset + (slot % 2) * cw, UiKit.U(_s, TradeLineTop + TradeLineH * (slot / 2)));
    }

    private void TradesPlace(Town t, bool snap, float dt)
    {
        int slot = 0;
        foreach (var l in _tLines)
        {
            bool open = TradeListed(t, l.Trade);
            l.Open = open;
            if (!open) { l.Placed = false; continue; }
            var want = TradeSlot(slot++);
            if (snap || !l.Placed) { l.At = l.From = l.To = want; l.MoveT = -1f; l.Placed = true; }
            else if (want != l.To) { l.From = l.At; l.To = want; l.MoveT = 0f; }
            if (l.MoveT < 0f) continue;
            l.MoveT += dt;
            float u = Math.Min(1f, l.MoveT / TradesFadeSeconds);
            l.At = l.From.Lerp(l.To, u * u * (3f - 2f * u));
            if (l.MoveT >= TradesFadeSeconds) { l.At = l.To; l.MoveT = -1f; }
        }
        foreach (var l in _tLines)
        {
            l.A = l.Open ? Math.Min(1f, l.A + dt / TradesFadeSeconds) : 0f;
            if (snap && l.Open) l.A = 1f;
            bool vis = l.Open && l.A > 0.001f;
            if (l.Row.Visible != vis) l.Row.Visible = vis;
            if (!vis) continue;
            var at = l.At.Round();
            if (l.Row.Position != at) l.Row.Position = at;
            l.Row.Modulate = new Color(1, 1, 1, l.A * _formA);
        }
    }

    private void TradesFormFrame(Town t, float dt)
    {
        int n = TradesOpenNow(t);
        if (n != _tOpen) { _tOpen = n; _tWantCompact = Zones.TradesCompact(n); }
        // Never while the pointer is on the card (either card: they share the rectangle).
        if (_formT < 0f && _tWantCompact != _tCompact && !_trades.GetGlobalRect().HasPoint(_root.GetGlobalMousePosition())) _formT = 0f;
        if (_formT >= 0f)
        {
            _formT += dt;
            float half = TradesFadeSeconds / 2f;
            if (_formT >= half && _tCompact != _tWantCompact)
            {
                // At the middle the lines do not show: rearranged and put in their new places at once.
                _tCompact = _tWantCompact;
                foreach (var l in _tLines) { l.Arrange(_tCompact); l.Placed = false; }
            }
            _formA = _formT >= TradesFadeSeconds ? 1f : Math.Abs(_formT - half) / half;
            if (_formT >= TradesFadeSeconds) _formT = -1f;
        }
        // The height: the form's for the lines open, eased over 0.2 s.
        float want = Zones.TradesCardPx(_tOpen, _tCompact);
        if (want != _tHTo) { _tHFrom = _tH; _tHTo = want; _tHT = 0f; }
        if (_tHT >= 0f)
        {
            _tHT += dt;
            float u = Math.Min(1f, _tHT / TradesFadeSeconds);
            _tH = _tHFrom + (_tHTo - _tHFrom) * u * u * (3f - 2f * u);
            if (_tHT >= TradesFadeSeconds) { _tH = _tHTo; _tHT = -1f; }
        }
        SetTradesHeights();
        TradesPlace(t, false, dt);
    }

    /// <summary>Both cards the same height (whole pixels; set only when it changes).</summary>
    private void SetTradesHeights()
    {
        float h = MathF.Round(_tH);
        if (_trades.Size.Y != h) _trades.Size = new Vector2(_trades.Size.X, h);
        if (_person != null && _person.Size.Y != h) _person.Size = new Vector2(_person.Size.X, h);
    }
}
