using System;
using System.Threading.Tasks;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game.Tests;

/// <summary>
/// The game review of n7 step 3, item 4 (--shepherd, --shepherd-window=WxH): the shepherd's felt hat and its candidates
/// (assets/src/models/villager-trades2.py: dark, limecrown, tall, concrete) rendered in the game at the play view's
/// metres per pixel in a window of 1920 x 1080 or 1280 x 720 (true size there). sh-grid: one row per hat (today's
/// first), one column per tunic colour of TownVillagers.Clothes; sh-groups: one column per hat, three pairs down it: the
/// shepherd beside a carrier, the shepherd behind a reaper in a queue, the shepherd beside a Helper's dark hair;
/// sh-ground: the ground alone (the board crops against it). Board: tools/mockup/hats_shepherd.py.
/// </summary>
public partial class AssetAudit
{
    private bool _shepherd;
    private Vector2I _shepherdWindow = new(1920, 1080);
    public static readonly string[] ShepherdHats =
        { "villager-head-felthat", "villager-head-felthat-dark", "villager-head-felthat-limecrown", "villager-head-felthat-tall", "villager-head-felthat-concrete" };

    private static Node3D ShGrid(float walker)
    {
        var n = new Node3D { Name = "Subject" };
        for (int r = 0; r < ShepherdHats.Length; r++)
            for (int c = 0; c < TownVillagers.Clothes.Length; c++)
            {
                var f = TradeFigure(0, walker, Good.None, 0, ShepherdHats[r], TownVillagers.Clothes[c], 0f);
                f.Position = new Vector3((c - 2f) * 2.0f * walker, 0, (r - 2f) * 2.6f * walker);
                n.AddChild(f);
            }
        return n;
    }

    private static Node3D ShGroups(float walker)
    {
        var n = new Node3D { Name = "Subject" };
        for (int h = 0; h < ShepherdHats.Length; h++)
        {
            float x = (h - 2f) * 3.4f * walker;
            void Put(int idx, string head, float dx, float dz, Good g = Good.None, float yaw = 0f)
            {
                var f = TradeFigure(idx, walker, g, 0, head, null, g == Good.None ? 0f : 1f);
                f.Position = new Vector3(x + dx * walker, 0, dz * walker);
                f.Rotation = new Vector3(0, yaw, 0);
                n.AddChild(f);
            }
            // Beside a carrier (River kerchief), both facing the viewer.
            Put(1, "villager-head-kerchief", -0.75f, -3.0f);
            Put(4, ShepherdHats[h], 0.75f, -3.0f);
            // Behind a reaper in a queue (the reaper nearer the viewer, both facing up the lane).
            Put(2, "villager-head-strawhat", 0f, 0.55f, Good.None, MathF.PI);
            Put(4, ShepherdHats[h], 0.05f, -0.45f, Good.None, MathF.PI);
            // Beside a Helper's dark hair.
            Put(3, "villager-head-helper-soot", -0.75f, 3.2f);
            Put(4, ShepherdHats[h], 0.75f, 3.2f);
        }
        return n;
    }

    private async Task ShepherdShots(float play1080, float walker)
    {
        GetWindow().Size = _shepherdWindow;
        await Frames(8);
        string tag = $"{_shepherdWindow.X}x{_shepherdWindow.Y}";
        var at = new Vector3((_spot.X + 0.5f) * TownGround.Cell, 0, (_spot.Y + 0.5f) * TownGround.Cell);
        foreach (var (name, build) in new (string, Func<Node3D>)[]
                 {
                     ("ground", () => new Node3D { Name = "Subject" }), ("grid", () => ShGrid(walker)), ("groups", () => ShGroups(walker)),
                 })
        {
            var row = build();
            row.Position = at;
            Main.MapOrigin.AddChild(row);
            Main.Rig.Yaw.Rotation = Vector3.Zero;
            Main.Rig.Place(Centre(at, 1.2f * walker, play1080, 0f), play1080);
            await SnapFull($"sh-{name}-{tag}");
            row.QueueFree();
            await Frames(2);
        }
        Notes.Add($"shepherd shots {tag} in {_dir} (play1080={play1080:0.0}, walker={walker:0.00})");
    }
}
