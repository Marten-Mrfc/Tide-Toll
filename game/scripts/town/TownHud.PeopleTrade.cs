using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// n7 trades (build sheet part 2): the villager's card's trade. The title "Joss · Reaper" (name bold, trade muted); line 2
/// "Likes reaping · by the well lane" (the home dropped whole when it does not fit; a like whose trade is not open is not
/// said); the last line "Trade" and one cap of 40 x 32 per open trade, the Helper last: the current one darker paper with
/// an ink border of 2, the liked one with an ink corner fold, each with a one-line tooltip. A click sets the trade (that
/// villager is yours from then on). The map tags: "Joss, reaper" on hover; the first three villagers the town gives a
/// trade show their tag for 2 s. The one-time hint is the fifth first hint (TownHud.FirstMinute.cs). Step 3: up to seven
/// caps; when they do not fit with the word "Trade" before them the word goes and the caps take the line, and if they
/// still do not fit they narrow (never under 32 units).
/// </summary>
public partial class TownHud
{
    public const float TradeCapW = 40, TradeCapMinW = 32, TradeCapH = 32, TradeCapsX = 60, TradeCapsY = 112, TradeCapGap = 4;
    public const float AutoTagSeconds = 2f;
    public const int AutoTags = 3;
    private static readonly string[] LikesWords = { "", "Likes carrying water", "Likes reaping", "Likes milling", "Likes keeping sheep", "Likes weaving", "Likes carrying to the boats" };
    private static readonly string[] TradeTitle = { "Helper", "Carrier", "Reaper", "Miller", "Shepherd", "Weaver", "Porter" };

    private Label _pTrade = null!, _pCapsLabel = null!;
    private readonly Button[] _caps = new Button[TradeLines];
    private readonly TradeMark[] _capFold = new TradeMark[TradeLines];
    private readonly TextureRect[] _capIcon = new TextureRect[TradeLines];
    private StyleBoxFlat _capCurrent = null!, _capRest = null!, _capHover = null!;
    private readonly int[] _capLook = new int[TradeLines];
    private int _capSig = int.MinValue, _titleSig = int.MinValue;

    /// <summary>The cap of a trade on the open card (tests click it), and whether it shows as current / liked.</summary>
    public Rect2 TradeCapRect(Trade t) => _caps[CapIndex(t)].Visible ? _caps[CapIndex(t)].GetGlobalRect() : new Rect2();
    public bool TradeCapCurrent(Trade t) => _capLook[CapIndex(t)] == 2;
    /// <summary>The look of a cap now: 0 rest, 1 hovered, 2 current (tests).</summary>
    public int TradeCapLook(Trade t) => _capLook[CapIndex(t)];
    public bool TradeCapLiked(Trade t) => _capFold[CapIndex(t)].Visible;
    private static int CapIndex(Trade t) => t == Trade.None ? TradeLines - 1 : (int)t - 1;
    /// <summary>Whether the word "Trade" shows before the caps, and the caps' width now (pixels), for tests.</summary>
    public bool TradeCapsLabelShown => _pCapsLabel.Visible;
    public float TradeCapWidthPx { get; private set; }

    private void BuildPersonTrade(int pad, int inner)
    {
        float s = _s;
        _pTrade = UiKit.Fixed(s, UiKit.Body, UiKit.UiFont, UiKit.Muted);
        _pTrade.Name = "Trade"; _pTrade.Position = new Vector2(pad, UiKit.U(s, 8)); _pTrade.Size = new Vector2(inner, UiKit.U(s, 24));
        _person.AddChild(_pTrade);
        _pCapsLabel = UiKit.Fixed(s, UiKit.Caption, UiKit.UiFont, UiKit.Muted);
        _pCapsLabel.Name = "TradeLabel"; _pCapsLabel.Text = "Trade";
        _pCapsLabel.Position = new Vector2(pad, UiKit.U(s, TradeCapsY)); _pCapsLabel.Size = new Vector2(UiKit.U(s, TradeCapsX - 16), UiKit.U(s, TradeCapH));
        _pCapsLabel.VerticalAlignment = VerticalAlignment.Center;
        _person.AddChild(_pCapsLabel);
        int r = UiKit.U(s, 4);
        _capCurrent = PillStyle(UiKit.PaperDarker, Math.Max(1, UiKit.U(s, 2)), UiKit.Ink, r);
        _capRest = PillStyle(UiKit.Paper, 1, UiKit.Muted, r);
        // Review of step 3, item 9: the hovered cap's border one step lighter (Packed earth) than the current one's Ink, so
        // two caps never look chosen at once.
        _capHover = PillStyle(UiKit.PaperLight, 1, Palette.PackedEarth, r);
        for (int k = 0; k < TradeLines; k++)
        {
            var tr = TradeOrder[k];
            var b = new Button { Name = "Cap" + TradeTitle[(int)tr], Flat = true, FocusMode = Control.FocusModeEnum.None, Visible = false };
            foreach (var st in new[] { "normal", "hover", "pressed", "focus", "hover_pressed", "disabled" }) b.AddThemeStyleboxOverride(st, new StyleBoxEmpty());
            b.Size = new Vector2(UiKit.U(s, TradeCapW), UiKit.U(s, TradeCapH));
            var face = new Panel { Name = "Face", MouseFilter = Control.MouseFilterEnum.Ignore, Size = b.Size };
            face.AddThemeStyleboxOverride("panel", _capRest);
            b.AddChild(face);
            var ic = UiKit.IconRect(s, IconOr(TradeIcons[(int)tr], "ui-coin"), 24);
            ic.MouseFilter = Control.MouseFilterEnum.Ignore;
            ic.Position = ((b.Size - new Vector2(UiKit.U(s, 24), UiKit.U(s, 24))) / 2f).Round();
            b.AddChild(ic);
            _capIcon[k] = ic;
            var fold = new TradeMark { Name = "Fold", Kind = TradeMark.Shape.Fold, Colour = UiKit.Ink, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
            fold.Size = new Vector2(UiKit.U(s, 10), UiKit.U(s, 10)); // review 7a: 10 units (8 was a speck at 720)
            fold.Position = new Vector2(b.Size.X - fold.Size.X, 0);
            b.AddChild(fold);
            _capFold[k] = fold;
            // A click sets the trade (the villager is yours from then on); a click on its current cap hands it back to the town.
            b.Pressed += () =>
            {
                if (SelectedVillager < 0 || !_personF.On) return;
                var t = _drv.Town;
                var v = t.Villager(SelectedVillager);
                if (v.Trade == tr && v.TradeByPlayer) t.GiveVillagerBackToTown(SelectedVillager);
                else t.SetVillagerTrade(SelectedVillager, tr);
            };
            _person.AddChild(b);
            _caps[k] = b;
            _capLook[k] = -1;
        }
        _capSig = int.MinValue; _titleSig = int.MinValue;
    }

    /// <summary>The title's trade, line 2 and the caps: made only when what they say changes.</summary>
    private void PersonTradeFrame(Town t, int id, VillagerView v)
    {
        int tsig = HashCode.Combine(id, v.Trade, v.Likes, _s);
        if (tsig != _titleSig)
        {
            _titleSig = tsig;
            string name = t.VillagerName(id);
            _pName.Text = name;
            float nw = UiKit.UiBold.GetStringSize(name, HorizontalAlignment.Left, -1, UiKit.Type(_s, UiKit.Body)).X;
            _pTrade.Text = " · " + TradeTitle[(int)v.Trade];
            _pTrade.Position = new Vector2(_pName.Position.X + MathF.Ceiling(nw), _pTrade.Position.Y);
            _pTrade.Size = new Vector2(Math.Max(0, _pName.Size.X - MathF.Ceiling(nw)), _pTrade.Size.Y);
            _pHome.Text = LikeAndHome(t, v, _pHome.Size.X, UiKit.Type(_s, UiKit.Caption));
        }
        int open = 0;
        foreach (var tr in TradeOrder) if (TradeListed(t, tr)) open++;
        int csig = HashCode.Combine(v.Trade, v.Likes, open, id, _person.Size.X);
        var mouse = _root.GetGlobalMousePosition();
        if (csig != _capSig)
        {
            _capSig = csig;
            LayCaps(t, v, open);
        }
        for (int k = 0; k < TradeLines; k++)
        {
            if (!_caps[k].Visible) continue;
            int look = TradeOrder[k] == v.Trade ? 2 : _caps[k].GetGlobalRect().HasPoint(mouse) ? 1 : 0;
            if (look == _capLook[k]) continue;
            _capLook[k] = look;
            _caps[k].GetChild<Panel>(0).AddThemeStyleboxOverride("panel", look == 2 ? _capCurrent : look == 1 ? _capHover : _capRest);
        }
    }

    /// <summary>The caps of the open trades on the Trade line: after the word "Trade" when they fit there at 40; else the
    /// word goes and they start at the card's padding; else they narrow to share the line (never under 32 units).</summary>
    private void LayCaps(Town t, VillagerView v, int open)
    {
        float s = _s;
        int pad = UiKit.U(s, 12), gap = UiKit.U(s, TradeCapGap), full = UiKit.U(s, TradeCapW);
        float right = _person.Size.X - pad, withLabel = UiKit.U(s, TradeCapsX);
        float need = open * full + (open - 1) * gap;
        bool label = withLabel + need <= right;
        float x = label ? withLabel : pad;
        float cw = label || pad + need <= right ? full : Math.Max(UiKit.U(s, TradeCapMinW), MathF.Floor((right - pad - (open - 1) * gap) / open));
        if (_pCapsLabel.Visible != label) _pCapsLabel.Visible = label;
        TradeCapWidthPx = cw;
        int h = UiKit.U(s, TradeCapH), icon = UiKit.U(s, 24);
        for (int k = 0; k < TradeLines; k++)
        {
            var tr = TradeOrder[k];
            bool on = TradeListed(t, tr);
            _caps[k].Visible = on;
            if (!on) continue;
            var size = new Vector2(cw, h);
            if (_caps[k].Size != size)
            {
                _caps[k].Size = size;
                _caps[k].GetChild<Panel>(0).Size = size;
                _capIcon[k].Position = ((size - new Vector2(icon, icon)) / 2f).Round();
                _capFold[k].Position = new Vector2(size.X - _capFold[k].Size.X, 0);
            }
            _caps[k].Position = new Vector2(x, UiKit.U(s, TradeCapsY));
            x += cw + gap;
            _capFold[k].Visible = tr != Trade.None && v.Likes == tr;
            _capLook[k] = -1;
        }
    }

    /// <summary>"Likes reaping · by the well lane"; the home dropped whole when it does not fit; "Lives by the well lane"
    /// while the like's trade is not open.</summary>
    public static string LikeAndHome(Town t, VillagerView v, float room, int px)
    {
        string home = HomeWords(t, v);
        if (v.Likes == Trade.None) return home;
        string like = (int)v.Likes < LikesWords.Length ? LikesWords[(int)v.Likes] : "";
        if (like.Length == 0) return home;
        string both = like + " · " + (home.StartsWith("Lives ") ? home.Substring(6) : home);
        return UiKit.UiFont.GetStringSize(both, HorizontalAlignment.Left, -1, px).X <= room ? both : like;
    }

    // ---- Tooltips of the caps ----

    private Control? PersonCapOwner(Vector2 p)
    {
        if (!_person.Visible || _person.Modulate.A < 0.5f || SelectedVillager < 0) return null;
        foreach (var c in _caps) if (c.Visible && c.GetGlobalRect().HasPoint(p)) return c;
        return null;
    }

    /// <summary>What a trade does, after "Weaver: " on its cap's tooltip (by (int)Trade).</summary>
    private static readonly string[] CapDoes =
    {
        "works where it pays most", "draws water and carries it home", "brings in the grain", "grinds the grain into flour",
        "brings in the wool", "makes the cloth", "carries grain and flour to the boats",
    };

    /// <summary>Review of step 3, item 8: what the trade does and what a click does. "Weaver: makes the cloth. Click to
    /// make Rohese a weaver."; the liked one says so ("Rohese likes this work, +5%."); the current one says whose choice it
    /// is and, when it is yours, that a click gives the villager back to the town.</summary>
    private string? PersonCapTip(Control owner)
    {
        for (int k = 0; k < TradeLines; k++)
        {
            if (owner != _caps[k] || SelectedVillager < 0) continue;
            var t = _drv.Town;
            var v = t.Villager(SelectedVillager);
            var tr = TradeOrder[k];
            string who = t.VillagerName(SelectedVillager);
            int likes = (int)Math.Round(TownRules.TradeLikes * 100);
            var sb = new System.Text.StringBuilder(TradeTitle[(int)tr]).Append(": ").Append(CapDoes[(int)tr]).Append('.');
            if (tr != Trade.None && v.Likes == tr) sb.Append(' ').Append(who).Append(likes > 0 ? $" likes this work, +{likes}%." : " likes this work.");
            if (v.Trade != tr) sb.Append(" Click to make ").Append(who).Append(tr == Trade.None ? " a Helper." : " a " + TradeOne[(int)tr] + ".");
            else if (v.TradeByPlayer) sb.Append(' ').Append(who).Append("'s trade, chosen by you. Click to give ").Append(who).Append(" back to the town.");
            else sb.Append(' ').Append(who).Append("'s trade, chosen by the town.");
            return sb.ToString();
        }
        return null;
    }

    // ---- Map tags: the first three villagers the town gives a trade ----

    private readonly Label?[] _autoTag = new Label?[AutoTags];
    private readonly int[] _autoWho = new int[AutoTags];
    private readonly Trade[] _autoTrade = new Trade[AutoTags];
    private readonly float[] _autoStartedAt = { -1, -1, -1 };
    private float _autoClock;
    private readonly float[] _autoAge = new float[AutoTags], _autoA = new float[AutoTags];
    private int _autoGiven;
    /// <summary>Seconds since the last tag was due to start (a tag that comes sooner waits for AutoTagGap).</summary>
    private float _sinceTag = 99f;
    public const float AutoTagGap = 0.5f;

    private void BuildAutoTags()
    {
        for (int k = 0; k < AutoTags; k++)
        {
            _autoTag[k] = Tag("TradeTag" + k, UiKit.Caption);
            _autoAge[k] = AutoTagSeconds; _autoA[k] = 0f; _autoWho[k] = -1;
        }
    }

    private void TradesEvent(in TownEvent e)
    {
        if (e.Kind != TownEventKind.TradeChanged || e.Level != 0 || e.Index == 0 || _autoGiven >= AutoTags) return;
        int k = _autoGiven++;
        var l = _autoTag[k];
        if (l == null) return;
        // One after another, about half a second apart (the town's first filling lands in one batch).
        float wait = Math.Max(0f, AutoTagGap - _sinceTag);
        _autoWho[k] = e.Villager; _autoAge[k] = -wait;
        _sinceTag = -wait;
        _autoTrade[k] = (Trade)255; // the text is made when it shows, from the trade it has then (a batch of events may move it on)
    }

    /// <summary>A new town: the first three tags again.</summary>
    private void ResetTradeTags() { _autoGiven = 0; _sinceTag = 99f; Array.Fill(_autoStartedAt, -1f); for (int k = 0; k < AutoTags; k++) { _autoAge[k] = AutoTagSeconds; _autoWho[k] = -1; } }

    private void AutoTagsFrame(float dt)
    {
        var v = _main.Villagers;
        _sinceTag += dt;
        _autoClock += dt;
        for (int k = 0; k < AutoTags; k++)
        {
            var l = _autoTag[k];
            if (l == null) continue;
            _autoAge[k] += dt;
            bool want = _autoWho[k] >= 0 && _autoWho[k] < _drv.Town.VillagerCount && _autoAge[k] >= 0f && _autoAge[k] < AutoTagSeconds && PickingOnForCards && _autoWho[k] != _tagFor;
            _autoA[k] = Math.Clamp(_autoA[k] + (want ? dt : -dt) / 0.12f, 0f, 1f);
            bool show = _autoA[k] > 0.001f && _autoWho[k] >= 0;
            if (show && _autoStartedAt[k] < 0) _autoStartedAt[k] = _autoClock;
            if (l.Visible != show) l.Visible = show;
            if (!show) continue;
            var tr = _drv.Town.Villager(_autoWho[k]).Trade;
            if (tr != _autoTrade[k])
            {
                _autoTrade[k] = tr;
                l.Text = _drv.Town.VillagerName(_autoWho[k]) + ", " + TradeOne[(int)tr];
                l.ResetSize();
            }
            var head = _main.Rig.LocalToScreen(v.FeetLocal(_autoWho[k]) + new Vector3(0, v.FigureHeight, 0));
            l.Position = (head - new Vector2(l.Size.X / 2f, l.Size.Y + UiKit.Px(_s, 6))).Round();
            // Fix round: placed by the map tags' rules: never cut by the window, never on a card, a kept tag or a showing
            // tooltip (grown a little), and none for a villager under the interface; such a tag fades out.
            if (_autoAge[k] >= 0f && AutoTagBlocked(new Rect2(l.Position, l.Size), _main.Rig.LocalToScreen(v.FeetLocal(_autoWho[k]))))
                _autoAge[k] = AutoTagSeconds;
            l.Modulate = new Color(1, 1, 1, _autoA[k]);
        }
    }

    private bool AutoTagBlocked(Rect2 r, Vector2 feet)
    {
        if (OverInterface(feet) || Over(_trades, feet)) return true;
        if (!new Rect2(Vector2.Zero, GetViewport().GetVisibleRect().Size).Encloses(r)) return true;
        foreach (var c in _cardRects) if (c.Intersects(r)) return true;
        if (_trades.Visible && _trades.GetGlobalRect().Intersects(r)) return true;
        if (_person.Visible && _person.GetGlobalRect().Intersects(r)) return true;
        if (_tip.Visible && _tip.GetGlobalRect().Grow(UiKit.Px(_s, 40)).Intersects(r)) return true;
        float gap = UiKit.Px(_s, 4);
        foreach (var kr in _keptRects) if (kr.Intersects(r.Grow(gap))) return true;
        return false;
    }

    /// <summary>Opacity of the auto tags now (tests: they fade, never switch in one frame).</summary>
    public float AutoTagAlpha(int k) => _autoA[k];
    public int AutoTagsGiven => _autoGiven;
    /// <summary>Seconds since tag k began to show (negative while it waits its turn; tests).</summary>
    public float AutoTagAge(int k) => _autoAge[k];
    /// <summary>The interface's clock (seconds of frame time) when tag k first showed (-1 not yet; tests).</summary>
    public float AutoTagStartedAt(int k) => _autoStartedAt[k];
}
