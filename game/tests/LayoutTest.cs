using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game.Tests;

/// <summary>
/// game-layout (night 3, layout sheet v2 section 8): the interface audit tour's states (u01..u41, same ids), each one
/// checked on the sheet's canvases instead of pictured: the HUD is built for each canvas (TownHud.ForceCanvas) and its
/// controls, found by their stable names, are held to the sheet. Rules: 1 zone rectangles, 2 no overlaps, 3 nothing cut
/// (also with the longest texts of LayoutFixture), 4 the middle free, 5 the attention budget (counted and printed, not
/// failed this round), 6 only the sheet's styles, 7 rows and key caps, 8 TipRect. Failures are collected and printed
/// (first 60) and fail the step at the end.
/// </summary>
public partial class LayoutTest : UiAudit
{
    protected override string AuditMarker => "LAYOUT PASS";

    /// <summary>The sheet's canvases: (canvas pixels, interface scale s) for 1920x1080 and 1280x720 windows at 80, 100
    /// and 150 percent, and 1366x768 and 2560x1440 windows at 100.</summary>
    public static readonly (Vector2 canvas, float s, string name)[] Canvases =
    {
        (new Vector2(2400, 1350), 1f, "1920x1080@80"), (new Vector2(1920, 1080), 1f, "1920x1080@100"), (new Vector2(1280, 720), 1f, "1920x1080@150"),
        (new Vector2(1600, 900), 0.78f, "1280x720@80"), (new Vector2(1280, 720), 0.78f, "1280x720@100"), (new Vector2(1280f / 1.5f, 480), 0.78f, "1280x720@150"),
        (new Vector2(1366, 768), 0.78f, "1366x768@100"), (new Vector2(2560, 1440), 1440f / 1080f, "2560x1440@100"),
    };

    private readonly List<string> _fails = new();
    private readonly SortedDictionary<string, int> _failKinds = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, int> _failGroups = new(StringComparer.Ordinal);
    private int _states, _checks, _maxLoud, _maxQuiet;
    private string _budgetNote = "", _forms = "";

    protected override Task? StateHook(string id) => CheckState(id);

    private void Fail(string rule, string id, string canvas, string what)
    {
        _failKinds[rule] = _failKinds.TryGetValue(rule, out int n) ? n + 1 : 1;
        // Grouped by rule, canvas and the part named first (row numbers dropped), every failure counted.
        string part = what.Split(' ')[0].Replace("LayoutTest/Main/Hud/Root/", "");
        part = System.Text.RegularExpressions.Regex.Replace(part, "Row[0-9]+", "Row*");
        string key = $"{rule} {canvas} {part}";
        _failGroups[key] = _failGroups.TryGetValue(key, out int g) ? g + 1 : 1;
        if (_fails.Count < 400) _fails.Add($"{rule} {id} {canvas}: {what}");
    }

    private async Task CheckState(string id)
    {
        _states++;
        // n7: the villager's card docked under the ledger (its zone must fit beside everything else); n7 trades: every
        // other state the Trades card in the same zone instead (shown from the first field on), so both meet every canvas.
        int keep = Main.Hud.SelectedVillager;
        bool tradesCard = _states % 2 == 0 && T.TradesShown;
        if (T.VillagerCount > 0) Main.Hud.Select(tradesCard ? -1 : 0);
        foreach (var (canvas, s, name) in Canvases)
        {
            Main.Hud.ForceCanvas(canvas, s);
            await Frames(3);
            LayoutRules.Check(Main, Main.Hud, new HudZones(canvas, s), id, name, Fail, ref _checks, out int loud, out int quiet, out string counted);
            if (loud > _maxLoud || quiet > _maxQuiet) _budgetNote = $"{id} {name}: {counted}";
            _maxLoud = Math.Max(_maxLoud, loud); _maxQuiet = Math.Max(_maxQuiet, quiet);
        }
        Main.Hud.ForceCanvas(null);
        Main.Hud.Select(keep);
        await Frames(2);
        GD.Print($"LAYOUT state {id} checked on {Canvases.Length} canvases");
    }

    private async Task FixtureWorstCase()
    {
        foreach (var (canvas, s, name) in Canvases)
            for (int card = 0; card < 2; card++)
            {
                Main.Hud.Select(-1);
                Main.Hud.ForceCanvas(null);
                await Frames(1);
                if (T.VillagerCount > 0 && card == 0) Main.Hud.Select(0);
                Main.Hud.ForceCanvas(canvas, s);
                await Frames(3);
                LayoutFixture.Apply(Main.Hud);
                await Frames(1);
                LayoutRules.CheckFit(Main.Hud, new HudZones(canvas, s), card == 0 ? "fixture" : "fixture-trades", name, Fail, ref _checks);
                // n7 step 3: the card's form and room with the longest texts in (and the villager's card the same height).
                LayoutRules.CheckTrades(Main.Hud, T, new HudZones(canvas, s), card == 0 ? "fixture" : "fixture-trades", name, Fail, ref _checks);
                // Code review 3: the pass must look at its card: shown, with a size; the Trades pass with all seven lines
                // (or cells) on screen; the villager's pass with seven caps.
                _checks++;
                if (card == 1 && (Main.Hud.TradesCardAlpha < 0.99f || Main.Hud.TradesCardRect.Size.Y <= 0)) Fail("T-worst", "fixture-trades", name, $"the Trades card does not show ({Main.Hud.TradesCardAlpha:0.00}, {Main.Hud.TradesCardRect})");
                if (card == 0 && T.VillagerCount > 0 && (Main.Hud.PersonCardAlpha < 0.99f || Main.Hud.PersonCardRect.Size.Y <= 0)) Fail("T-worst", "fixture", name, $"the villager's card does not show ({Main.Hud.PersonCardAlpha:0.00})");
                int onScreen = 0, caps = 0;
                foreach (var tr in TownHud.TradeOrder) { if (Main.Hud.TradeLineRect(tr).Size.X > 0) onScreen++; if (Main.Hud.TradeCapRect(tr).Size.X > 0) caps++; }
                _checks++;
                if (card == 1 && onScreen != TownHud.TradeLines) Fail("T-worst", "fixture-trades", name, $"{onScreen} lines on screen in the worst case, not {TownHud.TradeLines}");
                if (card == 0 && T.VillagerCount > 0 && caps != TownHud.TradeLines) Fail("T-worst", "fixture", name, $"{caps} caps on screen in the worst case, not {TownHud.TradeLines}");
                if (card == 1) _forms += $" {name}:{Main.Hud.TradesLinesOpen}{(Main.Hud.TradesCompactForm ? "c" : "f")}";
                if (card == 0) LayoutRules.CheckCatalogue(Main.Hud, new HudZones(canvas, s), name, Fail, ref _checks);
            }
    }

    protected override async Task AfterTour()
    {
        await ShopSamples();
        // Rule 3 with the longest real text of every kind (LayoutFixture), on every canvas.
        // n7 trades: once with the villager's card and once with the Trades card (they share the zone).
        // n7 step 3: the worst case, seven lines and seven caps, whatever the simulation opens (TownHud.WithEveryTrade).
        await TownHud.WithEveryTrade(FixtureWorstCase);
        Main.Hud.ForceCanvas(null);
        await Frames(2);
        GD.Print($"LAYOUT budget (rule 5, a failure above its limits): most loud {_maxLoud} (limit 3), most quiet {_maxQuiet} (limit 4); worst: {_budgetNote}");
        foreach (var kv in _failKinds) GD.Print($"LAYOUT rule {kv.Key}: {kv.Value} failures");
        foreach (var kv in _failGroups) GD.Print($"LAYOUT group {kv.Key}: {kv.Value}");
        for (int i = 0; i < Math.Min(60, _fails.Count); i++) GD.Print("LAYOUT FAIL " + _fails[i]);
        // And the first three of every rule (a rule with few failures is not hidden behind a common one).
        foreach (var kv in _failKinds)
        {
            int shown = 0;
            for (int i = 60; i < _fails.Count && shown < 3; i++) if (_fails[i].StartsWith(kv.Key + " ")) { GD.Print("LAYOUT FAIL " + _fails[i]); shown++; }
        }
        GD.Print("LAYOUT trades forms (lines open, c compact, f full):" + _forms);
        Notes.Add($"states={_states} canvases={Canvases.Length} checks={_checks} failures={_fails.Count} loud<={_maxLoud} quiet<={_maxQuiet}");
        Check(_fails.Count == 0, $"{_fails.Count} layout failures (first: {(_fails.Count > 0 ? _fails[0] : "")})");
    }
}
