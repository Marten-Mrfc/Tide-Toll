using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TideToll.Sim.Town;

namespace TideToll.Tools;

/// <summary>
/// harbour --seeds 1,3,6,9 --out DIR
/// n6 round 9: the river about the landing from the plan, as JSON (one file a seed: harbour-SEED.json) for
/// tools/mockup/harbour_plot.py: the map's water cells, the harbour pool's cells, the cells the pool may not take, the quay's
/// rows, the berths and post 0 (both kinds' rectangles), the barge's and the rowboat's line.
/// </summary>
public static class HarbourCommand
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static int Run(Dictionary<string, string> opt)
    {
        string dir = opt.TryGetValue("out", out var o) ? o : "build/n6/harbour";
        Directory.CreateDirectory(dir);
        foreach (var part in (opt.TryGetValue("seeds", out var s) ? s : "1,3,6,9").Split(','))
        {
            int seed = int.Parse(part, Inv);
            var tp = TownPlanner.Build(seed);
            var rp = TownRiverPlanner.Build(tp);
            var taken = TownRiverHarbour.Taken(rp, tp);
            int n = tp.Map.Size;
            int y0 = Math.Max(0, (int)rp.BerthY[0] - 10), y1 = Math.Min(n - 1, (int)(rp.WaitY[0] + 14));
            var sb = new StringBuilder();
            sb.Append(Inv, $"{{\"seed\":{seed},\"n\":{n},\"y0\":{y0},\"y1\":{y1},\"landing\":{rp.LandingRow},\"draw\":{rp.DrawRow},\"stack\":{(rp.Stack ? "true" : "false")},\"poolQuay\":{rp.PoolQuay},\"poolPost\":{rp.PoolPost},");
            sb.Append(Inv, $"\"quay\":[{(rp.BerthY[0] + rp.BerthY[1]) / 2 - 4.5:0.###},{(rp.BerthY[0] + rp.BerthY[1]) / 2 + 4.5:0.###},{Town.QuayFace:0.###}],");
            sb.Append("\"rows\":[");
            for (int y = y0; y <= y1; y++)
            {
                if (y > y0) sb.Append(',');
                sb.Append('"');
                for (int x = 0; x < n; x++) { int c = y * n + x; sb.Append(tp.Map.Water[c] != 0 ? 'w' : rp.Pool[c] != 0 ? 'p' : taken[c] ? 't' : '.'); }
                sb.Append('"');
            }
            sb.Append("],\"west\":[");
            for (int y = y0; y <= y1; y++) sb.Append(Inv, $"{(y > y0 ? "," : "")}{rp.West[y]}");
            sb.Append("],\"places\":[");
            bool first = true;
            foreach (int p in Town.Places(rp))
                for (int k = 0; k < 2; k++)
                {
                    Town.PlacePose(rp, p, k, out double x, out double y, out double ux, out double uy);
                    sb.Append(Inv, $"{(first ? "" : ",")}{{\"name\":\"{Town.PlaceName(p)}\",\"kind\":{k},\"x\":{x:0.###},\"y\":{y:0.###},\"ux\":{ux:0.####},\"uy\":{uy:0.####},\"h\":{TownRulesRiver.BoatLength[k] / 2:0.###},\"w\":{TownRulesRiver.BoatHalfBeam[k]:0.###}}}");
                    first = false;
                }
            sb.Append("],\"line\":[");
            for (int k = 0; k < 2; k++)
            {
                sb.Append(k > 0 ? ",[" : "[");
                bool f2 = true;
                for (double y = y0; y <= y1 + 1; y += 0.25) { sb.Append(Inv, $"{(f2 ? "" : ",")}[{Town.LineAt(rp, k, y):0.###},{y:0.###}]"); f2 = false; }
                sb.Append(']');
            }
            sb.Append("]}");
            string path = Path.Combine(dir, $"harbour-{seed}.json");
            File.WriteAllText(path, sb.ToString());
            Console.WriteLine($"seed {seed}: {path} (pool {rp.PoolQuay} cells at the quay, {rp.PoolPost} at post 0{(rp.Stack ? ", the berths work as a stack" : "")})");
        }
        return 0;
    }
}
