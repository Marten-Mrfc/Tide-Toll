using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>The boats' parts as built once (hulls, crew, cargo in the hold; the wake is RiverBoats.Wake.cs): round 4 and n3, with the
/// night-6 oars as parts of their own (rowboat.glb nodes oar-l, oar-r, swept by RiverBoats.Life.cs).</summary>
public partial class RiverBoats
{
    private MeshInstance3D?[] _oarL = Array.Empty<MeshInstance3D?>(), _oarR = Array.Empty<MeshInstance3D?>();

    /// <summary>Undo the hull's fit scale on a child placed in game metres.</summary>
    private static Node3D Unscaled(Node3D child, Node3D hull)
    {
        float k = 1f / Math.Max(0.01f, hull.Scale.X);
        child.Scale *= k;
        child.Position *= k;
        return child;
    }

    /// <summary>A hull fitted to its length, its front (+Z) along the boat's heading. A rowboat with its oars as parts
    /// gives them back (oars), pivoted at the rowlocks.</summary>
    private static Node3D Hull(string model, float length, out (MeshInstance3D l, MeshInstance3D r)? oars)
    {
        var aabb = ModelLib.Mesh(model).GetAabb();
        float l = Math.Max(0.1f, Math.Max(aabb.Size.X, aabb.Size.Z));
        var root = new Node3D { Visible = false };
        oars = null;
        Node3D m;
        if (ModelLib.HasPart(model, "oar-l") && ModelLib.HasPart(model, "oar-r") && ModelLib.HasPart(model, "hull"))
        {
            m = new Node3D { Name = "Model" };
            m.AddChild(ModelLib.PartInstance(model, "hull", "Hull"));
            var ol = ModelLib.PartInstance(model, "oar-l", "OarL");
            var or = ModelLib.PartInstance(model, "oar-r", "OarR");
            m.AddChild(ol); m.AddChild(or);
            oars = (ol, or);
        }
        else m = ModelLib.Instance(model, "Model");
        // Hull models are long along x or z; turn an x-long one so its length runs along +Z.
        if (aabb.Size.X > aabb.Size.Z) m.Rotation = new Vector3(0, MathF.PI / 2f, 0);
        root.Scale = Vector3.One * (length / l);
        root.AddChild(m);
        return root;
    }

    private void SetCargo(int i, Good g, bool barge)
    {
        foreach (var c in _cargo[i]) c?.QueueFree();
        if (g == Good.Cloth) { SetClothRolls(i, barge); _cargoGood[i] = g; return; }
        string model = TownVillagers.LoadModel(g);
        // Round n3 (RV): the load models are built in a carrier's frame (held at the hands), so each piece is set down by
        // its own box: its foot on the deck, its middle on its spot, two by three in the hold (the barge's hold is
        // amidships, the rowboat's between its thwarts), a little larger than a carried load so the good reads.
        var aabb = ModelLib.Mesh(model).GetAabb();
        // (n6 round 10: sized to the slim barge's hold, 1.2 by 2.9 m inside its coaming, two by three, nothing over its sides)
        // (n6 round 10, the code review: every piece inside the hold's outline: no wider than PieceMax, a little turned)
        float deck = barge ? 0.72f : 0.25f, zc = barge ? -0.1f : 0.1f, dzr = barge ? 0.9f : 0.72f, dxc = barge ? 0.6f : 0.5f;
        float r0 = 0.5f * MathF.Sqrt(aabb.Size.X * aabb.Size.X + aabb.Size.Z * aabb.Size.Z);
        float sc = Math.Min(barge ? 1.45f : 1.5f, PieceMax(barge) / Math.Max(0.01f, 2f * r0));
        _cargoReach[i] = dxc / 2f + sc * r0;
        var mid = aabb.Position + aabb.Size / 2f;
        for (int k = 0; k < CargoSlots; k++)
        {
            var m = ModelLib.Instance(model, "Cargo" + k);
            int col = k % 2, rowk = k / 2;
            m.Scale = Vector3.One * sc;
            m.Rotation = new Vector3(0, (k % 3) * 0.12f - 0.12f, 0);
            var off = m.Basis * new Vector3(mid.X, aabb.Position.Y, mid.Z);
            m.Position = new Vector3((col - 0.5f) * dxc, deck, zc + (rowk - 1f) * dzr) - off;
            m.Visible = false;
            _float[i].AddChild(m);
            _cargo[i][k] = m;
        }
        _cargoGood[i] = g;
    }

    private static BoxMesh? _baleMesh, _tieMesh;
    private float[] _cargoReach = Array.Empty<float>();
    /// <summary>A cargo piece's widest (metres, any turn): two side by side inside the hold's outline.</summary>
    private static float PieceMax(bool barge) => barge ? 0.56f : 0.44f;
    /// <summary>For tests: how far boat i's cargo reaches out from its middle line (metres), and the hull's inner half
    /// beam at the hold (metres; barge.py's 0.84 m at the gunwale less its band, rowboat.py's 1.2 m times 0.86 at the fit).</summary>
    public float CargoReach(int i) => i < _cargoReach.Length ? _cargoReach[i] : 0;
    public float HoldHalf(int i) => _barged[i] ? 0.84f * 0.88f : 1.2f * 0.86f * _row[i].Scale.X;

    /// <summary>n6 round 10 (review r9 item 10: "cloth no longer looks like bales"): cloth in a hold is baled: a Brick bale
    /// tied twice with Soot brick cord, two to a row across the hold, so a hold of cloth fills like a hold of sacks.</summary>
    private void SetClothRolls(int i, bool barge)
    {
        _baleMesh ??= new BoxMesh { Size = new Vector3(0.52f, 0.42f, 0.7f), Material = Palette.Matte(Palette.Brick) };
        _tieMesh ??= new BoxMesh { Size = new Vector3(0.56f, 0.46f, 0.07f), Material = Palette.Matte(Palette.Thatch) };
        float sc = barge ? 1f : 0.7f;
        float deck = barge ? 0.72f : 0.25f, zc = barge ? -0.1f : 0.1f, dzr = barge ? 0.85f : 0.55f, dxc = barge ? 0.58f : 0.5f;
        _cargoReach[i] = dxc / 2f + sc * 0.31f;   // (a bale's half width with its tie, turned at most 0.08)
        for (int k = 0; k < CargoSlots; k++)
        {
            int col = k % 2, rowk = k / 2;
            var m = new MeshInstance3D { Name = "Cargo" + k, Mesh = _baleMesh, Visible = false };
            m.Scale = Vector3.One * sc;
            m.Rotation = new Vector3(0, ((k * 37) % 5 - 2) * 0.04f, 0);
            m.Position = new Vector3((col - 0.5f) * dxc, deck + 0.21f * sc, zc + (rowk - 1f) * dzr);
            for (int t = -1; t <= 1; t += 2)
                m.AddChild(new MeshInstance3D { Name = "Tie", Mesh = _tieMesh, Position = new Vector3(0, 0, t * 0.2f) });
            _float[i].AddChild(m);
            _cargo[i][k] = m;
        }
    }

    /// <summary>Round n3 (RV): someone aboard: the boatman at the rowboat's stern, the skipper at the barge's tiller.</summary>
    private static Node3D? Crew(bool barge)
    {
        if (!ModelLib.Has("villager")) return null;
        var man = ModelLib.Instance("villager", barge ? "Skipper" : "Boatman");
        man.Scale = Vector3.One * (barge ? 0.95f : 0.8f);
        man.Position = barge ? new Vector3(0.4f, 0.75f, -3.6f) : new Vector3(0, 0.15f, -1.45f);
        return man;
    }
}
