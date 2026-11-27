using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>The boats' parts as built once (hulls, crew, cargo in the hold, the wake's V): round 4 and n3, with the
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
        float sc = barge ? 2.0f : 1.5f;
        float deck = barge ? 0.8f : 0.25f, zc = barge ? -0.35f : 0.1f, dzr = barge ? 1.05f : 0.72f, dxc = barge ? 1.0f : 0.62f;
        var mid = aabb.Position + aabb.Size / 2f;
        for (int k = 0; k < CargoSlots; k++)
        {
            var m = ModelLib.Instance(model, "Cargo" + k);
            int col = k % 2, rowk = k / 2;
            m.Scale = Vector3.One * sc;
            m.Rotation = new Vector3(0, (k % 3) * 0.35f - 0.35f, 0);
            var off = m.Basis * new Vector3(mid.X, aabb.Position.Y, mid.Z);
            m.Position = new Vector3((col - 0.5f) * dxc, deck, zc + (rowk - 1f) * dzr) - off;
            m.Visible = false;
            _float[i].AddChild(m);
            _cargo[i][k] = m;
        }
        _cargoGood[i] = g;
    }

    private static CylinderMesh? _rollMesh;

    /// <summary>After the review (n3 RV): cloth in a hold is plain rolled bolts (style sheet section 6): Brick cylinders laid
    /// across the hold, two to a row, no stripe (the carried cloth's Limewash stripe read as a second awning on a barge).</summary>
    private void SetClothRolls(int i, bool barge)
    {
        _rollMesh ??= new CylinderMesh
        {
            TopRadius = 0.24f, BottomRadius = 0.24f, Height = 0.95f, RadialSegments = 8, Rings = 1,
            Material = new StandardMaterial3D { AlbedoColor = Palette.Brick, Roughness = 1f },
        };
        float sc = barge ? 1f : 0.7f;
        float deck = barge ? 0.8f : 0.25f, zc = barge ? -0.35f : 0.1f, dzr = barge ? 0.75f : 0.5f, dxc = barge ? 1.05f : 0.72f;
        for (int k = 0; k < CargoSlots; k++)
        {
            int col = k % 2, rowk = k / 2;
            var m = new MeshInstance3D { Name = "Cargo" + k, Mesh = _rollMesh, Visible = false };
            m.Scale = Vector3.One * sc;
            m.Rotation = new Vector3(0, 0, MathF.PI / 2f);   // lying across the hold (along the boat's X)
            m.Position = new Vector3((col - 0.5f) * dxc, deck + 0.24f * sc, zc + (rowk - 1f) * dzr);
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

    private static ArrayMesh? _wakeMesh;

    /// <summary>Night 6: a V of broken water from the bow back past the stern, flat on the water: two arms, each a
    /// strip that is brightest at its inner edge and fades outward and aft, and a pale furrow behind the stern. It
    /// is drawn for a 4 m boat moving toward +Z (origin at the bow); RiverBoats scales it with speed and fades it.</summary>
    private static ArrayMesh WakeMesh()
    {
        if (_wakeMesh != null) return _wakeMesh;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        float y = 0.06f;
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float aa, float ab, float ac, float ad)
        {
            var p = Palette.Paper;
            st.SetColor(new Color(p, aa)); st.AddVertex(a);
            st.SetColor(new Color(p, ab)); st.AddVertex(b);
            st.SetColor(new Color(p, ac)); st.AddVertex(c);
            st.SetColor(new Color(p, aa)); st.AddVertex(a);
            st.SetColor(new Color(p, ac)); st.AddVertex(c);
            st.SetColor(new Color(p, ad)); st.AddVertex(d);
        }
        const int seg = 6;
        for (int s = -1; s <= 1; s += 2)
            for (int k = 0; k < seg; k++)
            {
                float u0 = k / (float)seg, u1 = (k + 1) / (float)seg;
                // inner edge from the bow's shoulders out along 20 degrees; the strip widens aft
                float z0 = 1.6f - 9f * u0, z1 = 1.6f - 9f * u1;
                float x0 = s * (0.55f + 3.0f * u0), x1 = s * (0.55f + 3.0f * u1);
                float w0 = 0.25f + 0.9f * u0, w1 = 0.25f + 0.9f * u1;
                float a0 = 0.8f * (1 - u0), a1 = 0.8f * (1 - u1);
                Quad(new Vector3(x0, y, z0), new Vector3(x1, y, z1), new Vector3(x1 + s * w1, y, z1), new Vector3(x0 + s * w0, y, z0), a0, a1, 0, 0);
            }
        // the furrow: a pale band behind the stern, fading aft
        Quad(new Vector3(-0.35f, y, -2.2f), new Vector3(-0.2f, y, -6.5f), new Vector3(0.2f, y, -6.5f), new Vector3(0.35f, y, -2.2f), 0.55f, 0f, 0f, 0.55f);
        var mesh = st.Commit();
        mesh.SurfaceSetMaterial(0, new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        });
        _wakeMesh = mesh;
        return mesh;
    }
}
