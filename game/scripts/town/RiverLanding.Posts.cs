using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// n6 round 10 (boats-review-r9 item 7; the code review's waiting sign): the waiting places as the simulation has them.
/// Slot 0 is post 0; slot 1 the second berth's place, where a boat waits alongside while that berth is not bought. At
/// each, a mooring pile (mooring-pile.glb) at the near water's edge half a row ahead of the bow of a barge lying there,
/// clear of every hull; the waiting boat's line runs from its bow to the pile's ring (RiverBoats.Moorings: eased out
/// when it lies, in when it moves). Beside the pile on the bank, a small sign in the berth signs' family but plainly
/// not a loading berth's: a Slate frame, the good's icon, three dots for "waiting", and a slate bar of how much is
/// aboard (nothing is loaded here). Built with the quay; per frame only scales, moves and recolours.
/// </summary>
public partial class RiverLanding
{
    private readonly Node3D?[] _post = new Node3D?[2];
    private readonly Vector3[] _postAt = new Vector3[2];
    private readonly Node3D?[] _wsign = new Node3D?[2];
    private readonly Sprite3D?[] _wicon = new Sprite3D?[2];
    private readonly MeshInstance3D?[] _wbar = new MeshInstance3D?[2];
    private readonly float[] _wsignA = new float[2], _postA = { 1f, 1f };
    private readonly int[] _wsignBoat = { -1, -1 };
    private readonly Good[] _wsignGood = { Good.None, Good.None };
    public const float WaitSignScale = 1.15f;

    /// <summary>For tests: where waiting slot k's pile stands (map cells) and whether it shows.</summary>
    public Vector2 PileAt(int k) => k < 2 ? new Vector2(_postAt[k].X / Cell, _postAt[k].Z / Cell) : default;
    public bool PileShown(int k) => k < 2 && _post[k] != null && _post[k]!.Visible;

    /// <summary>For tests: what waiting slot k's sign says ("" when no boat lies there or it is not up yet): the good,
    /// loaded of wanted, "waiting".</summary>
    public string WaitSignText(int k)
    {
        if (k < 0 || k > 1 || _wsignA[k] < 0.5f) return "";
        var t = _drv.Town;
        int i = WaiterAt(t, k);
        if (i < 0) return "";
        var v = t.Boat(i);
        return $"{v.Good} {v.Loaded} of {v.Want}, waiting";
    }

    /// <summary>The boat lying waiting at slot k, or -1.</summary>
    private static int WaiterAt(Town t, int k)
    {
        for (int i = 0; i < t.BoatCount; i++)
        {
            var v = t.Boat(i);
            if (v.Phase == BoatPhase.Waiting && Math.Max(0, v.WaitSlot) == k) return i;
        }
        return -1;
    }

    private void BuildPosts()
    {
        var rp = _plan!;
        string model = ModelLib.Pick("mooring-pile", "quay-mooring-post");
        for (int k = 0; k < 2; k++)
        {
            int place = k == 0 ? Town.PlacePost0 : 1;
            // (the bow is up-river, against the place's heading: the pile half a row ahead of the bow of either kind lying there)
            double py = double.MaxValue;
            for (int kind = 0; kind < 2; kind++)
            {
                Town.PlacePose(rp, place, kind, out _, out double y, out _, out double uy);
                py = Math.Min(py, y - uy * (TownRulesRiver.BoatLength[kind] / 2 + 0.5));
            }
            double px = Town.WestAt(rp, py) + (k == 1 ? Town.QuayFace : 0) + 0.04;
            var foot = new Vector3((float)px * Cell, 0, (float)py * Cell);
            _postAt[k] = foot + new Vector3(0.31f, 1.25f, 0);
            var n = new Node3D { Name = "Pile" + k, Position = foot };
            n.AddChild(ModelLib.Instance(model, "Model"));
            _root!.AddChild(n);
            _post[k] = n;
            BuildWaitSign(k, foot + new Vector3(-1.35f, 0, 0.2f));
        }
    }

    private void BuildWaitSign(int k, Vector3 at)
    {
        var s = new Node3D { Name = "WaitSign" + k, Position = at, Scale = Vector3.One * 0.01f, Visible = false };
        var wood = Palette.Matte(Palette.PackedEarth);
        s.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.14f, 1.2f, 0.14f), Material = wood }, Position = new Vector3(0, 0.6f, 0) });
        var board = new Node3D { Name = "Board", Position = new Vector3(0, 1.45f, 0), Rotation = new Vector3(-MathF.PI * 25f / 180f, 0, 0) };
        s.AddChild(board);
        board.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.5f, 1.05f, 0.08f), Material = Palette.Matte(Palette.Limewash) } });
        board.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.64f, 1.19f, 0.05f), Material = Palette.Matte(Palette.SlateRoof) }, Position = new Vector3(0, 0, -0.035f) });
        _wicon[k] = new Sprite3D { Name = "Icon", Position = new Vector3(-0.3f, 0.12f, 0.06f), Shaded = false, DoubleSided = false, Modulate = new Color(1, 1, 1, 0) };
        board.AddChild(_wicon[k]);
        var dot = new SphereMesh { Radius = 0.075f, Height = 0.15f, RadialSegments = 8, Rings = 4, Material = Palette.Unlit(Palette.Ink) };
        for (int d = 0; d < 3; d++)
            board.AddChild(new MeshInstance3D { Name = "Dot" + d, Mesh = dot, Position = new Vector3(0.28f + 0.17f * d, 0.12f, 0.07f) });
        board.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.3f, 0.2f, 0.03f), Material = Palette.Unlit(Palette.Ink) }, Position = new Vector3(0, -0.34f, 0.05f) });
        _wbar[k] = new MeshInstance3D { Name = "Bar", Mesh = new BoxMesh { Size = new Vector3(1.22f, 0.13f, 0.03f), Material = Palette.Unlit(Palette.SlateRoof.Lerp(Palette.Paper, 0.3f)) }, Position = new Vector3(0, -0.34f, 0.075f), Scale = new Vector3(0.01f, 1, 1) };
        board.AddChild(_wbar[k]);
        _root!.AddChild(s);
        _wsign[k] = s;
    }

    private readonly float[] _wbarShown = new float[2];

    private void PostsFrame(Town t, float delta)
    {
        var rp = t.RiverPlan!;
        // the second berth's place has a pile only while that berth is not bought (and the berths are not a stack)
        bool second = t.RiverTrackLevel(ShopItemKind.Berth) < 1 && !rp.Stack;
        _postA[1] = Mathf.MoveToward(_postA[1], second ? 1f : 0f, delta * 1.5f);
        for (int k = 0; k < 2; k++)
        {
            if (_post[k] == null) continue;
            if (k == 1)
            {
                _post[1]!.Visible = _postA[1] > 0.01f;
                _post[1]!.Scale = new Vector3(1, Math.Max(0.01f, _postA[1]), 1);
            }
            int i = WaiterAt(t, k);
            if (i >= 0)
            {
                var v = t.Boat(i);
                if (v.Id != _wsignBoat[k] || v.Good != _wsignGood[k])
                {
                    _wsignBoat[k] = v.Id; _wsignGood[k] = v.Good;
                    var tex = Icon(v.Good);
                    _wicon[k]!.Texture = tex;
                    if (tex != null) _wicon[k]!.PixelSize = 0.62f / Math.Max(1, tex.GetHeight());
                }
                float fill = v.Want > 0 ? Math.Min(1f, v.Loaded / (float)v.Want) : 0;
                _wbarShown[k] = Mathf.MoveToward(_wbarShown[k], fill, delta * 1.5f);
            }
            _wsignA[k] = Mathf.MoveToward(_wsignA[k], i >= 0 ? 1f : 0f, delta * 2f);
            var s = _wsign[k]!;
            s.Visible = _wsignA[k] > 0.01f;
            s.Scale = Vector3.One * WaitSignScale * Math.Max(0.01f, _wsignA[k]);
            _wicon[k]!.Modulate = new Color(1, 1, 1, _wsignA[k]);
            _wbar[k]!.Scale = new Vector3(Math.Max(0.01f, _wbarShown[k]), 1, 1);
            _wbar[k]!.Position = new Vector3(-0.61f * (1 - Math.Max(0.01f, _wbarShown[k])), -0.34f, 0.075f);
        }
    }

    /// <summary>Where a waiting boat's line is made fast: the ring on its slot's pile (metres in the map's frame).</summary>
    public bool PostPoint(int slot, out Vector3 at)
    {
        at = default;
        if (_root == null || slot < 0 || slot >= _postAt.Length) return false;
        at = _postAt[slot];
        return true;
    }
}
