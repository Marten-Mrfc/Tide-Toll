using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// n7 step 3 (trades2-build-sheet.md "The interface"): the Trades card's two forms and its lines' places. Full: one line
/// per listed trade and the Helpers last, the card as tall as its lines (HudZones.TradesFullUnits), growing downward as
/// trades open; compact where the full card does not fit its room (HudZones.TradesCompact): two columns of cells, row
/// by row, the Helpers' cell last. The card shows a committed set of lines (<see cref="_listed"/>): a trade that opens
/// joins it at once when the form stays; when the form must change, nothing on the card changes (lines, height) while
/// the pointer is on the card, and the new line arrives with the change. A change of form: the height eases to the new
/// form's from its first frame; the lines fade out, are rearranged in the frame their opacity reaches 0 exactly, and fade
/// in (0.2 s in all); the rows take no clicks meanwhile. Every clock here steps at most BookMotion.MaxStep a frame (a
/// slow frame delays the motion, never jumps it). The villager's card always takes the Trades card's height.
/// </summary>
public partial class TownHud
{
    private int _tOpen;
    private readonly bool[] _listed = new bool[TradeLines];
    private bool _tCompact, _tWantCompact;
    private float _formT = -1f, _formA = 1f;
    private float _tH, _tHFrom, _tHTo, _tHT = -1f;

    /// <summary>The form now (tests), the lines on the card (the Helpers' included), whether a change of form is under way
    /// or waiting for the pointer to leave, the height the card is going to (pixels), and the lines' opacity in the frame
    /// of the last rearranging (tests: 0).</summary>
    public bool TradesCompactForm => _tCompact;
    public int TradesLinesOpen => _tOpen;
    public bool TradesFormSwitching => _formT >= 0f;
    public bool TradesFormWaiting { get; private set; }
    public float TradesCardTargetH => _tHTo;
    public float TradesRearrangeAlpha { get; private set; } = -1f;
    /// <summary>Opacity of a line now (its own fade times the form's), for tests.</summary>
    public float TradeLineAlpha(Trade t) => LineOf(t) is { } l && l.Row.Visible ? l.A * _formA : 0f;

    private static bool _showEveryTrade;
    /// <summary>game-layout's worst case: every line and cap shown whether its trade is open or not (the simulation may
    /// leave a trade closed for good, e.g. the porters'; the forms must still be proven for seven). Tests only: set
    /// through <see cref="WithEveryTrade"/>, which puts it back however the test ends.</summary>
    internal static bool ShowEveryTrade => _showEveryTrade;
    public static async System.Threading.Tasks.Task WithEveryTrade(Func<System.Threading.Tasks.Task> run)
    {
        _showEveryTrade = true;
        try { await run(); } finally { _showEveryTrade = false; }
    }

    /// <summary>Whether a trade may have its line and its cap: the Helpers always, a trade while it is open.</summary>
    private static bool TradeListed(Town t, Trade tr) => tr == Trade.None || _showEveryTrade || t.TradeOpen(tr);

    /// <summary>The trades that may be listed now (the Helpers' included), whatever the card shows yet.</summary>
    public static int TradesOpenNow(Town t)
    {
        int n = 0;
        foreach (var tr in TradeOrder) if (TradeListed(t, tr)) n++;
        return n;
    }

    private void CommitListed(Town t)
    {
        _tOpen = 0;
        for (int k = 0; k < TradeLines; k++) { _listed[k] = TradeListed(t, TradeOrder[k]); if (_listed[k]) _tOpen++; }
    }

    private void BuildTradesForm()
    {
        var t = _drv.Town;
        CommitListed(t);
        _tCompact = _tWantCompact = Zones.TradesCompact(_tOpen);
        _formT = -1f; _formA = 1f; TradesFormWaiting = false;
        foreach (var l in _tLines) { l.Arrange(_tCompact); l.Placed = false; }
        _tH = _tHFrom = _tHTo = Zones.TradesCardPx(_tOpen, _tCompact); _tHT = -1f;
        SetTradesHeights();
        TradesPlace(true, 0f);
    }

    /// <summary>The place of the line in slot <paramref name="slot"/> (0 the first open trade) in the form now.</summary>
    private Vector2 TradeSlot(int slot)
    {
        int inset = UiKit.U(_s, 4);
        if (!_tCompact) return new Vector2(inset, UiKit.U(_s, TradeLineTop + TradeLineH * slot));
        int cw = ((int)_trades.Size.X - 2 * inset) / 2;
        return new Vector2(inset + (slot % 2) * cw, UiKit.U(_s, TradeLineTop + TradeLineH * (slot / 2)));
    }

    private void TradesPlace(bool snap, float dt)
    {
        int slot = 0;
        for (int k = 0; k < TradeLines; k++)
        {
            var l = _tLines[k];
            bool open = _listed[k];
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
        dt = Math.Clamp(dt, 0f, BookMotion.MaxStep);
        int n = TradesOpenNow(t);
        bool changed = false;
        for (int k = 0; k < TradeLines && !changed; k++) changed = _listed[k] != TradeListed(t, TradeOrder[k]);
        if (changed && _formT < 0f)
        {
            bool want = Zones.TradesCompact(n);
            if (want == _tCompact) { CommitListed(t); _tWantCompact = want; TradesFormWaiting = false; }
            else
            {
                _tWantCompact = want;
                // Never while the pointer is on the card (either card: they share the rectangle); until then nothing changes.
                TradesFormWaiting = _trades.GetGlobalRect().HasPoint(_root.GetGlobalMousePosition());
                if (!TradesFormWaiting)
                {
                    _formT = 0f;
                    // The height goes to the new form's from the change's first frame.
                    StartHeight(Zones.TradesCardPx(n, want));
                }
            }
        }
        if (_formT >= 0f)
        {
            float half = TradesFadeSeconds / 2f, before = _formT;
            _formT += dt;
            if (before < half && _formT >= half)
            {
                // The frame the lines reach 0: rearranged here, at nothing shown; the rest of the step carries on next frame.
                _formA = 0f;
                CommitListed(t);
                _tCompact = _tWantCompact;
                foreach (var l in _tLines) { l.Arrange(_tCompact); l.Placed = false; }
                TradesRearrangeAlpha = _formA;
            }
            else _formA = _formT >= TradesFadeSeconds ? 1f : _formT < half ? 1f - _formT / half : (_formT - half) / half;
            if (_formT >= TradesFadeSeconds) { _formT = -1f; _formA = 1f; }
        }
        else StartHeight(Zones.TradesCardPx(_tOpen, _tCompact));
        if (_tHT >= 0f)
        {
            _tHT += dt;
            float u = Math.Min(1f, _tHT / TradesFadeSeconds);
            _tH = _tHFrom + (_tHTo - _tHFrom) * u * u * (3f - 2f * u);
            if (_tHT >= TradesFadeSeconds) { _tH = _tHTo; _tHT = -1f; }
        }
        SetTradesHeights();
        TradesPlace(false, dt);
    }

    private void StartHeight(float want)
    {
        if (want == _tHTo) return;
        _tHFrom = _tH; _tHTo = want; _tHT = 0f;
    }

    /// <summary>Both cards the same height (whole pixels; set only when it changes).</summary>
    private void SetTradesHeights()
    {
        float h = MathF.Round(_tH);
        if (_trades.Size.Y != h) _trades.Size = new Vector2(_trades.Size.X, h);
        if (_person != null && _person.Size.Y != h) _person.Size = new Vector2(_person.Size.X, h);
    }
}
