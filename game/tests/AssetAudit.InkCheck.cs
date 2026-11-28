using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game.Tests;

/// <summary>
/// game-ink (n8): the share of each model's pixels that the ink line covers, at the play view, against a ceiling per
/// kind (style sheet section 3). Each subject is pictured three times in a 640 x 480 window at the 1080p play view's
/// metres per pixel with the 1080p line width: as drawn, with the ink pass hidden, and with the subject hidden (the
/// ground alone). Model pixels = where the second differs from the third (cast shadows left out: a uniform darkening),
/// grown by 3 px for the outer line; ink = how far each pixel moved toward Ink between the first and the second,
/// summed. Prints "INK name share=.. ceiling=.." per subject and fails on any share above its ceiling.
/// --ink-board=DIR instead writes the before/after pictures at 1920 x 1080 (InkBoard).
/// </summary>
public partial class AssetAudit
{
    /// <summary>Ceilings (weighted ink share of the model's pixels), a little above the n8 look (style sheet section 3):
    /// cottages 0.14-0.20 -> 0.25, mill 0.22 -> 0.27, stall 0.27 -> 0.32, well 0.24 -> 0.30, street 0.23 -> 0.28,
    /// villagers 0.36 -> 0.42. Today's look before n8 measured 0.53-0.66 on the cottages.</summary>
    public static readonly (string name, float ceiling)[] InkCeilings =
    {
        ("cottage-a0", 0.25f), ("cottage-a1", 0.25f), ("cottage-a2", 0.25f), ("cottage-b0", 0.25f), ("cottage-b1", 0.25f),
        ("cottage-b2", 0.25f), ("cottage-c0", 0.25f), ("cottage-c1", 0.25f), ("cottage-c2", 0.25f),
        ("weaver-cottage", 0.25f), ("mill", 0.27f), ("market-stall", 0.32f), ("well", 0.30f),
        ("street", 0.28f), ("villagers-group", 0.42f), ("villagers-six-trades", 0.42f),
        // n6, the boats and the landing (measured 27 November, ceilings a little above): quay-deck 0.17, quay-crane 0.43
        // (solid jib), quay-treadwheel 0.54 (six treads; still the inkiest), stacks 0.26-0.40, mooring post 0.42,
        // rowboat 0.33, barge 0.27.
        ("quay-deck", 0.21f), ("quay-crane", 0.48f), ("quay-treadwheel", 0.60f), ("quay-stack-grain", 0.38f),
        ("quay-stack-flour", 0.46f), ("quay-stack-wool", 0.31f), ("quay-stack-cloth", 0.36f), ("quay-mooring-post", 0.47f),
        ("rowboat", 0.38f), ("barge", 0.32f),
    };

    private static readonly Trade[] GroupTrades = { Trade.None, Trade.Water, Trade.Grain, Trade.Flour, Trade.None, Trade.Grain };
    /// <summary>n7 step 3: the game's own heads in all six headwears (same places, turns and loads as villagers-group).</summary>
    private static readonly Trade[] SixTrades = { Trade.Water, Trade.Grain, Trade.Flour, Trade.Wool, Trade.Cloth, Trade.Boat };

    private Node3D InkSubject(string name, float walker)
    {
        if (name.StartsWith("cottage-"))
        {
            int v = "abc".IndexOf(name[8]), e = name[9] - '0';
            return Wrap(TownBuildings.CottageNode(v, e, 6f, 6f));
        }
        if (name == "street") return Street(walker);
        if (name == "villagers-trades-group") return TradesInkGroup(walker);
        if (name == "villagers-trades2-group") return Trades2InkGroup(walker);   // n7 step 3 (AssetAudit.Trades2.cs)   // n7 step 2 mock-up (AssetAudit.Trades.cs)
        if (name == "villagers-group" || name == "villagers-six-trades")
        {
            var trades = name == "villagers-group" ? GroupTrades : SixTrades;
            var n = new Node3D { Name = "Subject" };
            for (int i = 0; i < 6; i++)
            {
                // n7 trades: the game's own heads in a mixed group (two Helpers, a carrier, two reapers, a miller with apron).
                var f = TownVillagers.Figure(i, walker, i % 2 == 0 ? Good.None : (Good)(1 + i % 5), 0, i % 2, trade: trades[i]);
                f.Position = new Vector3((i % 3 - 1) * 1.6f * walker, 0, (i / 3) * 1.8f * walker);
                f.Rotation = new Vector3(0, 0.4f * (i - 2), 0);
                n.AddChild(f);
            }
            return n;
        }
        return Model(name, 1f);
    }

    /// <summary>The ink pass's line weight as a 1080p window draws it at this zoom (the check runs in 640 x 480).</summary>
    private void InkAs1080(float camSize1080)
    {
        float w = InkOutline.LinePx(1080f / camSize1080);
        foreach (var q in new[] { "InkHard", "InkSoft" })
        {
            var m = (ShaderMaterial)Main.Ink.GetNode<MeshInstance3D>(q).MaterialOverride;
            m.SetShaderParameter("width_px", w);
        }
    }

    private async Task InkCheck(float playSize, float play1080, float walker)
    {
        var fails = new List<string>();
        // Warm-up: the first frames after the window and camera change are not yet settled (the first subject
        // measured 0.73 instead of 0.18 without this).
        Main.Rig.Place(new Vector3((_spot.X + 0.5f) * TownGround.Cell, 0, (_spot.Y + 0.5f) * TownGround.Cell), playSize);
        Main.Rig.UserMoved = true;
        await Frames(20);
        // --ink-variants=a,b (any model names) measures those instead, with no ceiling (a look, not a check).
        var list = new List<(string, float)>(InkCeilings);
        if (_inkNames != null) { list.Clear(); foreach (var n in _inkNames) list.Add((n, 1f)); }
        // n7 trades: the first subject measured in a run read too high whatever it was (a villagers' group alone 0.53,
        // second in a run 0.36): the 20 frames above do not settle it. A warm-up subject is measured first and thrown away.
        GD.Print($"INK warm-up (villagers-group, not counted) share={await InkMeasure("villagers-group", walker, playSize, play1080):0.000}");
        foreach (var (name, ceiling) in list)
        {
            if (_only != null && !_only.Contains(name)) continue;
            float share = await InkMeasure(name, walker, playSize, play1080);
            string line = $"INK {name} share={share:0.000} ceiling={ceiling:0.00}";
            GD.Print(line);
            Notes.Add($"{name}={share:0.000}");
            if (share > ceiling) fails.Add(line);
            await Frames(1);
        }
        Check(fails.Count == 0, "ink above its ceiling: " + string.Join("; ", fails));
    }

    /// <summary>One subject's weighted ink share (the class summary), its pictures saved when --out-dir is given.</summary>
    private async Task<float> InkMeasure(string name, float walker, float playSize, float play1080)
    {
        {
            var at = new Vector3((_spot.X + 0.5f) * TownGround.Cell, 0, (_spot.Y + 0.5f) * TownGround.Cell);
            var subject = InkSubject(name, walker);
            subject.Position = at;
            Main.MapOrigin.AddChild(subject);
            var c = Bounds(subject).GetCenter();
            float size = name == "street" ? playSize * 1.2f : playSize;
            Main.Rig.Yaw.Rotation = Vector3.Zero;
            Main.Rig.Place(Centre(at + new Vector3(c.X, 0, c.Z), c.Y, size, 0f), size);
            Main.Rig.UserMoved = true;
            await Frames(3);
            InkAs1080(name == "street" ? play1080 * 1.2f : play1080);
            // The light on a newly placed model can change over its first frames (the first subject came out darker
            // in its second picture): picture it without ink before and after, and take the pair only when they agree.
            Image drawn = null!, noink = null!;
            for (int tries = 0; tries < 4; tries++)
            {
                Main.Ink.InkVisible = false;
                await Frames(2);
                var before = GetViewport().GetTexture().GetImage();
                Main.Ink.InkVisible = true;
                await Frames(2);
                drawn = GetViewport().GetTexture().GetImage();
                Main.Ink.InkVisible = false;
                await Frames(2);
                noink = GetViewport().GetTexture().GetImage();
                if (MeanDiff(before, noink) < 0.5f) break;
            }
            subject.Visible = false;
            await Frames(2);
            var ground = GetViewport().GetTexture().GetImage();
            Main.Ink.InkVisible = true;
            subject.QueueFree();
            if (_dir.Length > 0)
            {
                drawn.SavePng(System.IO.Path.Combine(_dir, $"ink-check-{name}.png"));
                noink.SavePng(System.IO.Path.Combine(_dir, $"ink-check-{name}-noink.png"));
                ground.SavePng(System.IO.Path.Combine(_dir, $"ink-check-{name}-ground.png"));
            }
            return InkShare(drawn, noink, ground);
        }
    }

    private static float MeanDiff(Image a, Image b)
    {
        byte[] x = a.GetData(), y = b.GetData();
        double s = 0;
        for (int i = 0; i < x.Length; i++) s += Math.Abs(x[i] - y[i]);
        return (float)(s / x.Length);
    }

    /// <summary>Weighted ink share of the model's pixels (see the class summary). Runs once per subject, not per frame.</summary>
    public static float InkShare(Image drawn, Image noink, Image ground)
    {
        int w = drawn.GetWidth(), h = drawn.GetHeight();
        byte[] a = drawn.GetData(), b = noink.GetData(), g = ground.GetData();
        int bpp = a.Length / (w * h);
        var model = new bool[w * h];
        for (int i = 0; i < w * h; i++)
        {
            int o = i * bpp;
            float d = 0, rmax = 0, rmin = 99, rsum = 0;
            for (int k = 0; k < 3; k++)
            {
                d = Math.Max(d, Math.Abs(b[o + k] - g[o + k]));
                float r = (b[o + k] + 1f) / (g[o + k] + 1f);
                rmax = Math.Max(rmax, r); rmin = Math.Min(rmin, r); rsum += r;
            }
            bool shadow = rmax - rmin < 0.12f && rsum / 3f < 0.97f && rsum / 3f > 0.3f;
            model[i] = d > 18 && !shadow;
        }
        for (int pass = 0; pass < 3; pass++)
        {
            var grown = (bool[])model.Clone();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (model[i]) continue;
                    grown[i] = (x > 0 && model[i - 1]) || (x < w - 1 && model[i + 1]) || (y > 0 && model[i - w]) || (y < h - 1 && model[i + w]);
                }
            model = grown;
        }
        int[] inkc = { 43, 38, 32 };
        double area = 0, sum = 0;
        for (int i = 0; i < w * h; i++)
        {
            if (!model[i]) continue;
            area++;
            int o = i * bpp;
            float diff = 0, full = 0;
            for (int k = 0; k < 3; k++)
            {
                diff = Math.Max(diff, Math.Abs(a[o + k] - b[o + k]));
                full = Math.Max(full, Math.Abs(b[o + k] - inkc[k]));
            }
            sum += Math.Clamp(diff / (full + 1f), 0f, 1f);
        }
        return area < 1 ? 0f : (float)(sum / area);
    }
}
