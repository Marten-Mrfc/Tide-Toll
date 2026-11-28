using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game.Tests;

/// <summary>
/// game-boats, the boats' look (n6 round 10, boats-review-r9 items 2, 4, 6), sampled every frame with the rest:
/// <list type="bullet">
/// <item>both blade tips of every drawn boat (the barge's sweeps, the rowboat's oars) lie over water, inside its row's
/// banks (the harbour pool included) and off the quay's face;</item>
/// <item>sweeps and oars are shipped whenever the boat is moored or waiting;</item>
/// <item>no wake shows on a boat that has been moored or waiting for a second;</item>
/// <item>while any part of a hull is in the drawbridge's rows (the drawn deck's width), the leaf is up and the drawn
/// opening holds the hull's whole width.</item>
/// </list>
/// </summary>
public partial class BoatsTest
{
    private long _cargoOut, _cargoSeen, _dry, _drySeen;
    private double _worstWet = 1e9;
    private long _signWrong, _signSeen, _pileOnHull;
    private long _tipDry, _notShipped, _wakeStill, _passBlocked, _passSamples, _tipSamples;
    private double _worstTip = 1e9, _worstOpen = 1e9;
    private double[] _stillFor = Array.Empty<double>();
    private double _lookClock = double.NaN;

    private void LookSample()
    {
        var t = T; var b = Main.Boats;
        var rp = t.RiverPlan;
        if (rp == null || b.Course == null) return;
        int n = t.BoatCount;
        if (_stillFor.Length != n) _stillFor = new double[n];
        double now = t.Time - TownRules.Dt * (1 - Main.Driver.Alpha);
        double dt = double.IsNaN(_lookClock) ? 0 : Math.Max(0, now - _lookClock);
        _lookClock = now;
        bool bridge = t.CrossingExists(RiverLinkKind.Drawbridge);
        // (the drawn bridge's rows, less 0.05 each side: the simulation's passage counts a hull by its length along the
        // rows, so a hull turned a few degrees may lie a few hundredths into a row it has left)
        double y0 = rp.DrawRow + 0.5 - Main.River.DeckHalf + 0.05, y1 = rp.DrawRow + 0.5 + Main.River.DeckHalf - 0.05;
        for (int i = 0; i < n; i++)
        {
            var v = t.Boat(i);
            var f = b.Follower(i);
            if (f == null || !b.Drawn(i) || v.Phase == BoatPhase.Gone || v.Id != f.Id) { if (i < _stillFor.Length) _stillFor[i] = 0; continue; }
            bool lies = v.Phase is BoatPhase.Moored or BoatPhase.Waiting;
            _stillFor[i] = lies ? _stillFor[i] + dt : 0;
            // the tips over water
            for (int s = -1; s <= 1; s += 2)
            {
                var tip = b.TipShown(i, s);
                if (tip.Y < 0 || tip.Y > rp.West.Length - 1) continue;
                _tipSamples++;
                double room = Math.Min(tip.X - Town.NearAt(rp, tip.Y), Town.EastAt(rp, tip.Y) - tip.X);
                _worstTip = Math.Min(_worstTip, room);
                if (room < 0) Fault(ref _tipDry, "tip", $"boat {i} ({v.Kind} {v.Phase}) {(s < 0 ? "left" : "right")} tip at ({tip.X:0.00},{tip.Y:0.00}) {room:0.00} over the bank (sweeps out {b.SweepsOut(i):0.00})");
            }
            if (lies && b.SweepsOut(i) > 0.001f) Fault(ref _notShipped, "ship", $"boat {i} ({v.Kind} {v.Phase}) sweeps out {b.SweepsOut(i):0.000}");
            // n6 round 10 (the second picture review): the hull's footprint over drawn water at this frame's tide
            if (Main.Ground.Water is { } water)
            {
                var at1 = b.Shown(i);
                double h1 = b.ShownHeading(i), c1 = Math.Cos(h1), s1 = Math.Sin(h1);
                double hl1 = TownRulesRiver.BoatLength[(int)v.Kind] / 2, hb1 = TownRulesRiver.BoatHalfBeam[(int)v.Kind];
                float tide = Main.River.TideDropShown, pk = Main.Ground.PoolShown;
                float worst = float.MinValue;
                for (int a1 = -2; a1 <= 2; a1++)
                    for (int q = -1; q <= 1; q += 2)
                    {
                        double ax = hl1 * a1 / 2.0, bx = hb1 * q;
                        double px = at1.X + c1 * ax - s1 * bx, py = at1.Y + s1 * ax + c1 * bx;
                        if (py < 0 || py > rp.West.Length - 1) continue;
                        worst = Math.Max(worst, water.WaterDist((float)px * RiverWater.Cell, (float)py * RiverWater.Cell, tide, pk));
                    }
                if (worst > float.MinValue)
                {
                    _drySeen++;
                    _worstWet = Math.Min(_worstWet, -worst);
                    if (worst > 0f) Fault(ref _dry, "dry", $"boat {i} ({v.Kind} {v.Phase}) at ({at1.X:0.00},{at1.Y:0.00}) {worst:0.00} m over drawn land (tide drop {tide:0.00} m)");
                }
            }
            // the cargo inside the hold's outline
            if (b.CargoShown(i) > 0)
            {
                _cargoSeen++;
                if (b.CargoReach(i) > b.HoldHalf(i)) Fault(ref _cargoOut, "cargo", $"boat {i} ({v.Kind} {v.Good}) cargo reaches {b.CargoReach(i):0.00} m of the hold's {b.HoldHalf(i):0.00}");
            }
            // the waiting sign names the boat lying at its place
            if (v.Phase == BoatPhase.Waiting && _stillFor[i] > 1.0)
            {
                _signSeen++;
                string said = b.Landing.WaitSignText(Math.Max(0, v.WaitSlot));
                if (!said.StartsWith($"{v.Good} {v.Loaded} of {v.Want}") || !said.Contains("waiting"))
                    Fault(ref _signWrong, "waitsign", $"boat {i} ({v.Kind}) waits at slot {v.WaitSlot}, its sign says \"{said}\"");
            }
            // no pile under a hull
            {
                var at0 = b.Shown(i);
                double h0 = b.ShownHeading(i), c0 = Math.Cos(h0), s0 = Math.Sin(h0);
                double hl0 = TownRulesRiver.BoatLength[(int)v.Kind] / 2 + 0.1, hb0 = TownRulesRiver.BoatHalfBeam[(int)v.Kind] + 0.1;
                for (int k = 0; k < 2; k++)
                {
                    if (!b.Landing.PileShown(k)) continue;
                    var p = b.Landing.PileAt(k) - at0;
                    if (Math.Abs(p.X * c0 + p.Y * s0) < hl0 && Math.Abs(-p.X * s0 + p.Y * c0) < hb0)
                        Fault(ref _pileOnHull, "pile", $"boat {i} ({v.Kind} {v.Phase}) over pile {k} at {b.Landing.PileAt(k)}");
                }
            }
            if (_stillFor[i] > 1.0 && b.Moving(i)) Fault(ref _wakeStill, "wake", $"boat {i} ({v.Kind} {v.Phase}) has a wake {b.WakeShown(i):0.00} after lying {_stillFor[i]:0.0} s");
            // the drawbridge's opening
            if (!bridge) continue;
            var at = b.Shown(i);
            double h = b.ShownHeading(i);
            double hl = TownRulesRiver.BoatLength[(int)v.Kind] / 2, hb = TownRulesRiver.BoatHalfBeam[(int)v.Kind];
            if (!RiverLayer.HullAcross(at.X, at.Y, Math.Cos(h), Math.Sin(h), hl, hb, y0, y1, out double lo, out double hi)) continue;
            _passSamples++;
            float leaf = Main.River.LiftShown;
            bool open = Main.River.Opening(leaf, out double o0, out double o1);
            double slack = open ? Math.Min(lo - o0, o1 - hi) : -9;
            _worstOpen = Math.Min(_worstOpen, slack);
            // the leaf all the way up while the hull is in the simulation's passage (its row); over the drawn bridge's
            // whole width, the hull under no part of it at the leaf's drawn angle
            bool inPass = RiverLayer.HullAcross(at.X, at.Y, Math.Cos(h), Math.Sin(h), hl, hb, rp.DrawRow + 0.05, rp.DrawRow + 0.95, out _, out _);
            if ((inPass && leaf < RiverLayer.LeafUp - 0.001f) || slack < 0)
                Fault(ref _passBlocked, "pass", $"boat {i} ({v.Kind} {v.Phase}) across {lo:0.00}..{hi:0.00} in the bridge's rows{(inPass ? " (in the passage)" : "")}, leaf {leaf:0.00}, opening {o0:0.00}..{o1:0.00}");
        }
    }

    private void LookReport()
    {
        Soft(_tipDry == 0, $"sweeps' and oars' tips always over water ({_tipDry} frames; least room {_worstTip:0.00} cells of {_tipSamples})");
        Soft(_notShipped == 0, $"sweeps and oars shipped whenever moored or waiting ({_notShipped} frames)");
        Soft(_wakeStill == 0, $"no wake on a boat lying still ({_wakeStill} frames)");
        Soft(_passBlocked == 0, $"the leaf up and the opening over the whole hull in the bridge's rows ({_passBlocked} frames of {_passSamples})");
        Soft(_cargoOut == 0 && _cargoSeen > 0, $"every cargo piece inside the hull's across-range ({_cargoOut} frames of {_cargoSeen})");
        Soft(_dry == 0 && _drySeen > 0, $"every hull over drawn water at every tide ({_dry} frames of {_drySeen}; most room {_worstWet:0.00} m)");
        Soft(_signWrong == 0, $"every boat lying at a waiting place has its sign showing its good and waiting ({_signWrong} of {_signSeen} frames)");
        Soft(_signSeen > 0, "the watch met a boat lying at a waiting place");
        Soft(_pileOnHull == 0, $"no hull over a mooring pile ({_pileOnHull} frames)");
        Soft(_passSamples > 0, "the watch met a hull in the drawbridge's rows");
        GD.Print($"BOATS LOOK tips {_tipSamples} least room {_worstTip:0.000} cells; passage {_passSamples} frames, least room in the opening {_worstOpen:0.000} cells; hulls on drawn water {_drySeen} least {_worstWet:0.00} m; not shipped {_notShipped}; wake lying {_wakeStill}");
    }
}
