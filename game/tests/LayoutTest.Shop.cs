using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace TideToll.Game.Tests;

/// <summary>
/// Follow-up to sheet v3: the shop's moving parts sampled every frame on the live interface (1920 x 1080): the tall /
/// compact switch eases (row heights pass through values between, rows never overlap one another, line 2 fades) and
/// the foot line never lies over a row while it arrives or leaves.
/// </summary>
public partial class LayoutTest
{
    private async Task ShopSamples()
    {
        var hud = Main.Hud;
        hud.ForceCanvas(new Vector2(1920, 1080), 1f);
        await Frames(4);
        // --shop-repeats=N (a working switch, not used by ./check): the switch there and back N times (default once).
        int repeats = 1;
        foreach (var arg in OS.GetCmdlineUserArgs()) if (arg.StartsWith("--shop-repeats=")) repeats = int.Parse(arg.Substring(15));
        for (int rep = 0; rep < repeats; rep++)
        foreach (bool toCompact in new[] { !hud.CompactShop, hud.CompactShop })
        {
            // Fix (game-layout intermittent on main): the switch starts only with the interface at rest: the shop built,
            // its rows set to a form, no switch or rebuild pending (the test's own ForceCanvas just before builds it anew).
            for (int k = 0; k < 120 && !hud.ShopAtRest; k++) await Frames(1);
            Check(hud.ShopAtRest, "the shop at rest before the switch");
            // The clock starts at a frame boundary just before the switch is asked for: the frame that begins the switch
            // counts its time from the frame before it, so that is where the 0.2 s begin.
            await Frames(1);
            // n7 follow-up: timed by the clock the slide runs on (the sum of the frames' own times, GetProcessDeltaTime),
            // not by the wall clock (Time.GetTicksMsec), which read 186 ms on a busy machine for a slide of 0.2 s of frames.
            double t0 = 0, tEnd = 0, clock = 0, gap = 0;
            int builds0 = hud.ShopCardBuilds, reinits0 = hud.ShopReinits;
            hud.CompactForce = toCompact;
            var heights = new HashSet<int>();
            int frames = 0, overlaps = 0, between = 0, backwards = 0;
            float last = hud.ShownItems.Count > 0 ? hud.RowNode(0).Button.Size.Y : 0;
            float lo = 40, hi = ShopRow.TallUnits;
            while (frames < 400)
            {
                await Frames(1);
                frames++;
                if (hud.ShownItems.Count == 0) break;
                float h = hud.RowNode(0).Button.Size.Y;
                heights.Add((int)MathF.Round(h));
                // The height moves one way only, along the slide's curve (never back, never in a jump to the end).
                if (toCompact ? h > last + 0.5f : h < last - 0.5f) backwards++;
                last = h;
                double dtMs = GetProcessDeltaTime() * 1000.0;
                clock += dtMs;
                gap = Math.Max(gap, dtMs);
                if (hud.ShopSwitching) tEnd = clock;
                if (h > lo + 0.5f && h < hi - 0.5f) between++;
                for (int i = 0; i + 1 < hud.ShownItems.Count; i++)
                {
                    var a = hud.RowNode(i); var b = hud.RowNode(i + 1);
                    if (a.Leaving || b.Leaving || a.Alpha < 0.5f || b.Alpha < 0.5f) continue;
                    if (a.Button.Position.Y + a.Button.Size.Y > b.Button.Position.Y + 0.5f) overlaps++;
                }
                if (!hud.ShopSwitching && frames > 2) break;
            }
            float ms = (float)(tEnd - t0);
            float hudMs = hud.LastSwitchSeconds * 1000f;
            string what = $"switch to {(toCompact ? "compact" : "tall")}: {frames} frames over {ms:0} ms (test's clock), slide {hudMs:0.0} ms in {hud.LastSwitchFrames} frames (the shop's clock), {between} with a height between, heights [{string.Join(",", heights)}], overlaps {overlaps}, backwards {backwards}, shop builds {hud.ShopCardBuilds - builds0}, re-initialisations {hud.ShopReinits - reinits0}";
            if (hud.ShopCardBuilds != builds0) GD.Print("LAYOUT shop built during the switch by: " + hud.LastBuildDuringSwitch.Replace('\n', '|'));
            GD.Print("LAYOUT shop " + what);
            Notes.Add(what);
            Check(hud.CompactShop == toCompact && hud.ShownItems.Count > 0, $"the shop switched ({what})");
            // It lasts the slide's time (0.2 s) on the clock the slide runs on (the frames' own times the shop advanced it
            // by, from the frame it began in to the frame it ended in), at most one frame longer, and shows heights between
            // on the way, at any frame rate. Fix round: was the test's own sum of frame times read one frame out of step
            // with the shop (the test resumes before the shop's frame), so it read 189 to 200 ms for the same slide.
            Check(hudMs >= TownHud.RowSlide * 1000 - 0.01f && hudMs <= TownHud.RowSlide * 1000 + gap + 0.01f && between >= 1 && backwards == 0, $"the switch eases over the slide's time ({what})");
            Check(overlaps == 0, $"no row overlaps the next during the switch ({what})");
        }
        // A rebuild of the interface in the middle of a switch (a window or interface size change in play): the switch goes
        // on from where it was and lasts the slide's time; the rows never snap.
        {
            for (int k = 0; k < 120 && !hud.ShopAtRest; k++) await Frames(1);
            bool to = !hud.CompactShop;
            await Frames(1);
            int b0 = hud.ShopCardBuilds;
            float lastH = hud.ShownItems.Count > 0 ? hud.RowNode(0).Button.Size.Y : 0, jump = 0;
            hud.CompactForce = to;
            int f = 0;
            while (f < 400)
            {
                await Frames(1);
                f++;
                if (f == 8) hud.ForceCanvas(new Vector2(1920, 1080), 1f);
                float h = hud.ShownItems.Count > 0 ? hud.RowNode(0).Button.Size.Y : lastH;
                jump = Math.Max(jump, Math.Abs(h - lastH));
                lastH = h;
                if (!hud.ShopSwitching && f > 10) break;
            }
            float ms = hud.LastSwitchSeconds * 1000f;
            string what = $"switch to {(to ? "compact" : "tall")} with a rebuild at its 8th frame: {f} frames, slide {ms:0.0} ms in {hud.LastSwitchFrames} frames, builds {hud.ShopCardBuilds - b0}, largest height step {jump:0.0} px";
            GD.Print("LAYOUT shop " + what);
            Check(hud.CompactShop == to && hud.ShopCardBuilds - b0 == 1 && ms >= TownHud.RowSlide * 1000 - 0.01f && ms <= TownHud.RowSlide * 1000 + 100f && jump <= 4f,
                $"the switch survives a rebuild ({what})");
        }
        hud.CompactForce = null;
        await Frames(30);
        // The foot arriving and leaving, every frame.
        int before = hud.FootOverRowFrames;
        foreach (string text in new[] { "Later: Sampled at level 99", "" })
        {
            hud.FootForce = text;
            int frames = 0;
            float maxA = 0, minA = 1;
            while (frames < 400)
            {
                await Frames(1);
                frames++;
                maxA = Math.Max(maxA, hud.FootAlpha); minA = Math.Min(minA, hud.FootAlpha);
                if (frames > 30 && (text.Length > 0 ? hud.FootAlpha >= 1 : hud.FootAlpha <= 0)) break;
            }
            string what = $"foot {(text.Length > 0 ? "in" : "out")}: {frames} frames, alpha {minA:0.00}..{maxA:0.00}";
            GD.Print("LAYOUT shop " + what);
            Check(text.Length > 0 ? hud.FootAlpha >= 1 : hud.FootAlpha <= 0, $"the foot arrived or left ({what})");
        }
        hud.FootForce = null;
        await Frames(30);
        Check(hud.FootOverRowFrames == before, $"the foot never lay over a row while it came and went ({hud.FootOverRowFrames - before} frames)");
        hud.ForceCanvas(null);
        await Frames(2);
    }
}
