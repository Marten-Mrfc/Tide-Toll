using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// Night 6 (boats-build-sheet.md, items 4 and 5; boats-design.md part C): the landing as a quay that works. A timber
/// quay on piles along the near bank (quay-deck.glb: planks in two tones, a kerb, the string piece, piles with pale
/// caps, a bollard with a coil of line and an iron ladder at each berth), its two berths a barge's length apart where
/// the boats' course lies them (<see cref="CourseRiver.BerthY"/>); it replaces the short jetty. Behind it, inside the
/// landing's plot, the yard: a stack on a pallet for each good a boat wants now (quay-stack-*.glb). A sign at each
/// berth, leaning back so it reads from above: the good's icon, a bar of how much is aboard, the bar's colour the time
/// left (green plenty, thatch some, brick little), a brick mark for a skipper's request. The crane and loading by hand
/// are RiverLanding.Crane.cs. Built once per river; per frame it only moves and recolours what it built.
/// </summary>
public partial class RiverLanding : Node3D
{
    public const float Cell = TownGround.Cell;
    /// <summary>How far the quay's water face stands out over the water (metres; the course's CourseShape.QuayFace).</summary>
    public const float FaceOut = 0.7f;
    /// <summary>The berth signs' size (the review: about three times the first one's).</summary>
    public const float SignScale = 1.6f;
    private TownDriver _drv = null!;
    private RiverBoats _boats = null!;
    private RiverPlan? _plan;
    private Node3D? _root;
    private float _edge, _cz, _reveal;           // the water's edge (x, metres), the quay's middle (z, metres)
    private readonly float[] _berthZ = new float[2];
    private readonly Node3D?[] _stack = new Node3D?[6];
    private readonly float[] _stackA = new float[6];
    private readonly Vector3[] _stackAt = new Vector3[6];
    private readonly Node3D?[] _sign = new Node3D?[2];
    private readonly Sprite3D?[] _icon = new Sprite3D?[2];
    private readonly MeshInstance3D?[] _bar = new MeshInstance3D?[2], _mark = new MeshInstance3D?[2];
    private readonly float[] _barShown = new float[2], _signA = new float[2];
    private readonly Good[] _signGood = { Good.None, Good.None };
    private readonly int[] _signBoat = { -1, -1 };
    private StandardMaterial3D _green = null!, _thatch = null!, _brick = null!;
    private readonly Texture2D?[] _goodIcon = new Texture2D?[6];

    public bool Built => _root != null;
    private MeshInstance3D? _deck;
    private float _grow = -1;
    /// <summary>For tests: 0 the one-berth quay, 1 the two-berth quay (it grows when the second berth is bought).</summary>
    public float QuayGrown => Math.Max(0, _grow);
    public bool Shown => _root != null && _root.Visible;

    public void Init(TownDriver drv, RiverBoats boats) { _drv = drv; _boats = boats; }

    /// <summary>For tests: what berth k's sign says ("" when no boat is at it): good, loaded of wanted, time-left
    /// colour (plenty, some, little), and "request" for a skipper's.</summary>
    public string SignText(int k)
    {
        var t = _drv.Town;
        int i = BoatFor(t, k);
        if (i < 0) return "";
        var v = t.Boat(i);
        return $"{v.Good} {v.Loaded} of {v.Want}, time {TimeWord(v)}" + (v.Request ? ", request of " + v.Skipper : "");
    }

    private Label3D? _tip;
    private int _tipSig = int.MinValue;
    /// <summary>For tests: the sign tooltip's text ("" when hidden).</summary>
    public string TipText => _tip != null && _tip.Visible ? _tip.Text : "";
    /// <summary>For tests: show the tooltip of berth k as if the pointer were on its sign (-1: the pointer decides).</summary>
    public int TipForced = -1;

    /// <summary>Night 6 (review): the words of a berth's sign when the pointer is on it: the good, how much of how much,
    /// the time left, the skipper's name on a request. The text is built only when what it says changes.</summary>
    private void SignTip(Town t)
    {
        int k = TipForced;
        if (k < 0)
        {
            var cam = GetViewport()?.GetCamera3D();
            if (cam != null)
            {
                var mp = GetViewport().GetMousePosition();
                var o = cam.ProjectRayOrigin(mp); var d = cam.ProjectRayNormal(mp);
                for (int j = 0; j < 2 && k < 0; j++)
                {
                    if (_sign[j] == null || !_sign[j]!.IsVisibleInTree()) continue;
                    var c = _sign[j]!.GlobalPosition + new Vector3(0, 2.0f, 0);
                    // distance from the sign's board to the pointer's ray
                    var w = c - o; float along = w.Dot(d);
                    if (along > 0 && (w - d * along).Length() < 2.0f * SignScale) k = j;
                }
            }
        }
        int i = k >= 0 ? BoatFor(t, k) : -1;
        if (_tip == null)
        {
            _tip = new Label3D { Name = "SignTip", Visible = false, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 34, PixelSize = 0.022f,
                Modulate = Palette.Ink, OutlineModulate = new Color(Palette.Paper, 0.95f), OutlineSize = 14, Font = UiKit.UiBold, NoDepthTest = true };
            _root!.AddChild(_tip);
        }
        if (i < 0) { _tip.Visible = false; return; }
        var v = t.Boat(i);
        int sig = HashCode.Combine(k, v.Id, v.Loaded, v.Want, TimeWord(v).Length, v.Request);
        if (sig != _tipSig)
        {
            _tipSig = sig;
            _tip.Text = $"{v.Good}: {v.Loaded} of {v.Want}\nTime: {TimeWord(v)}" + (v.Request ? "\nRequest of " + v.Skipper : "");
        }
        _tip.Position = _sign[k]!.Position + new Vector3(0, 4.2f, 0);
        _tip.Visible = true;
    }

    private static string TimeWord(BoatView v)
    {
        double f = v.PatienceMax > 0 ? v.Patience / v.PatienceMax : 1;
        return v.Phase != BoatPhase.Moored || f > 0.5 ? "plenty" : f > 0.25 ? "some" : "little";
    }

    /// <summary>The boat slot at berth k (coming in to it or lying at it), or -1.</summary>
    private static int BoatFor(Town t, int k)
    {
        for (int i = 0; i < t.BoatCount; i++)
        {
            var v = t.Boat(i);
            if (v.Berth == k && v.Phase is BoatPhase.Arriving or BoatPhase.Moored) return i;
        }
        return -1;
    }

    /// <summary>Berth k's bollard (the mooring line's end) and the quay's edge by the hold (the gangplank's end).</summary>
    public bool BerthPoints(int k, out Vector3 bollard, out Vector3 edge)
    {
        bollard = edge = default;
        if (_root == null || k < 0 || k > 1) return false;
        float deckX = _edge + FaceOut - 2.0f;              // the deck model's origin (its water face at x = 2.0)
        bollard = new Vector3(deckX + 1.7f, 0.85f, _berthZ[k] - 1.6f);
        edge = new Vector3(deckX + 1.95f, 0.5f, _berthZ[k] + 0.3f);
        return true;
    }

    private void BuildQuay(Town t, RiverPlan rp)
    {
        _root?.QueueFree();
        _root = new Node3D { Name = "Quay", Visible = false };
        AddChild(_root);
        _plan = rp;
        var course = _boats.Course!;
        double c = (course.BerthY[0] + course.BerthY[1]) / 2;
        _edge = (float)course.WestAt(c) * Cell;
        _cz = (float)c * Cell;
        _berthZ[0] = (float)course.BerthY[0] * Cell; _berthZ[1] = (float)course.BerthY[1] * Cell;
        // The deck: its model's x = 2.0 m is the water face; set FaceOut over the water.
        if (ModelLib.Has("quay-deck"))
        {
            _deck = ModelLib.Instance("quay-deck", "Deck");
            _deck.Position = new Vector3(_edge + FaceOut - 2.0f, 0, _cz);
            _root.AddChild(_deck);
        }
        _green = Palette.Unlit(Palette.CastIronGreen); _thatch = Palette.Unlit(Palette.Thatch); _brick = Palette.Unlit(Palette.Brick);
        BuildYard(t, rp);
        for (int k = 0; k < 2; k++) BuildSign(k);
        BuildCrane(t);
        BuildPosts();
        BuildBerthStacks();
    }

    private readonly Node3D?[,] _berthStack = new Node3D?[2, 6];
    private readonly float[,] _berthStackA = new float[2, 6];

    /// <summary>Night 6 (review): by each berth, on the deck's land side, a low stack of the good its boat wants (the
    /// same good as its sign), each good in its own look (quay-stack-*.glb).</summary>
    private void BuildBerthStacks()
    {
        Good[] goods = { Good.Grain, Good.Flour, Good.Wool, Good.Cloth };
        string[] model = { "quay-stack-grain", "quay-stack-flour", "quay-stack-wool", "quay-stack-cloth" };
        for (int k = 0; k < 2; k++)
            for (int g = 0; g < 4; g++)
            {
                if (!ModelLib.Has(model[g])) continue;
                var n = new Node3D { Name = $"BerthStack{k}{goods[g]}", Position = new Vector3(_edge + FaceOut - 2.0f + 0.3f, 0.5f, _berthZ[k] + 1.3f), Rotation = new Vector3(0, MathF.PI / 2f, 0), Scale = Vector3.One * 0.01f, Visible = false };
                n.AddChild(ModelLib.Instance(model[g], "Model"));
                _root!.AddChild(n);
                _berthStack[k, (int)goods[g]] = n;
            }
    }

    private void BerthStacks(Town t, float delta)
    {
        for (int k = 0; k < 2; k++)
        {
            int i = BoatFor(t, k);
            Good want = i >= 0 ? t.Boat(i).Good : Good.None;
            for (int g = 0; g < 6; g++)
            {
                var n = _berthStack[k, g];
                if (n == null) continue;
                _berthStackA[k, g] = Mathf.MoveToward(_berthStackA[k, g], (int)want == g ? 1f : 0f, delta * 1.5f);
                n.Visible = _berthStackA[k, g] > 0.01f;
                n.Scale = Vector3.One * Math.Max(0.01f, 0.75f * _berthStackA[k, g]);
            }
        }
    }

    private readonly Node3D?[] _post = new Node3D?[3];
    private readonly Vector3[] _postAt = new Vector3[3];

    /// <summary>Night 6 (review): a mooring post at each waiting place, on the near bank's water edge just ahead of where a
    /// waiting boat's bow lies (quay-mooring-post.glb: three lashed piles).</summary>
    private void BuildPosts()
    {
        var c = _boats.Course!;
        for (int k = 0; k < _post.Length; k++)
        {
            double top = c.PostTop(k, RiverBoats.RowLength);
            double y = top - 0.15;
            float x = (float)(c.WestMax(top, 0.4) + 0.2) * Cell;
            _postAt[k] = new Vector3(x, 1.1f, (float)y * Cell);
            if (!ModelLib.Has("quay-mooring-post")) continue;
            var n = new Node3D { Name = "Post" + k, Position = new Vector3(x, 0, (float)y * Cell), Scale = Vector3.One * 1.3f };
            n.AddChild(ModelLib.Instance("quay-mooring-post", "Model"));
            _root!.AddChild(n);
            _post[k] = n;
        }
    }

    /// <summary>Where a waiting boat's line is made fast (the post's head, metres in the map's frame).</summary>
    public bool PostPoint(int slot, out Vector3 at)
    {
        at = default;
        if (_root == null || slot < 0 || slot >= _postAt.Length) return false;
        at = _postAt[slot];
        return true;
    }

    /// <summary>The yard: inside the landing's plot, behind the quay's kerb, two by two stacks (grain, flour, wool, cloth).</summary>
    private void BuildYard(Town t, RiverPlan rp)
    {
        var p = rp.PlotOf(RiverPlotKind.Landing);
        float x0 = p.X * Cell + 0.4f, x1 = Math.Min((p.X + p.W) * Cell, _edge + FaceOut - 2.0f - 0.6f) - 0.3f;
        float z0 = p.Y * Cell + 0.4f, z1 = (p.Y + p.H) * Cell - 0.4f;
        if (x1 - x0 < 2.2f) { x0 = x1 - 2.2f; }
        Good[] goods = { Good.Grain, Good.Flour, Good.Wool, Good.Cloth };
        string[] model = { "quay-stack-grain", "quay-stack-flour", "quay-stack-wool", "quay-stack-cloth" };
        for (int g = 0; g < 4; g++)
        {
            int col = g % 2, row = g / 2;
            var at = new Vector3(x0 + (x1 - x0) * (0.27f + 0.5f * col), 0, z0 + (z1 - z0) * (0.27f + 0.5f * row));
            _stackAt[(int)goods[g]] = at;
            if (!ModelLib.Has(model[g])) continue;
            var s = new Node3D { Name = "Stack" + goods[g], Position = at, Rotation = new Vector3(0, MathF.PI / 2f, 0), Scale = Vector3.One * 0.01f, Visible = false };
            s.AddChild(ModelLib.Instance(model[g], "Model"));
            _root!.AddChild(s);
            _stack[(int)goods[g]] = s;
        }
    }

    /// <summary>A berth's sign on the quay's land side by the berth: two posts, a board leaning back 50 degrees toward the
    /// south (the camera's side), the good's icon on it, a bar below, a brick mark in the corner for a request.</summary>
    private void BuildSign(int k)
    {
        var s = new Node3D { Name = "Sign" + k, Position = new Vector3(_edge + FaceOut - 2.0f + 0.2f, 0.5f, _berthZ[k] - 1.5f), Scale = Vector3.One * SignScale };
        var wood = Palette.Matte(Palette.PackedEarth);
        for (int sx = -1; sx <= 1; sx += 2)
            s.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.14f, 1.3f, 0.14f), Material = wood }, Position = new Vector3(sx * 0.85f, 0.65f, 0) });
        // Night 6 (review): standing nearly upright (leaning back 25 degrees) toward the camera's side, large.
        var board = new Node3D { Name = "Board", Position = new Vector3(0, 1.35f, 0), Rotation = new Vector3(-MathF.PI * 25f / 180f, 0, 0) };
        s.AddChild(board);
        board.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.1f, 1.5f, 0.1f), Material = Palette.Matte(Palette.Limewash) } });
        board.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.25f, 1.65f, 0.06f), Material = wood }, Position = new Vector3(0, 0, -0.04f) });
        _icon[k] = new Sprite3D { Name = "Icon", Position = new Vector3(0, 0.15f, 0.07f), Shaded = false, DoubleSided = false, Modulate = new Color(1, 1, 1, 0) };
        board.AddChild(_icon[k]);
        board.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.0f, 0.34f, 0.04f), Material = Palette.Unlit(Palette.Ink) }, Position = new Vector3(0, -0.52f, 0.06f) });
        _bar[k] = new MeshInstance3D { Name = "Bar", Mesh = new BoxMesh { Size = new Vector3(1.9f, 0.26f, 0.04f) }, Position = new Vector3(0, -0.52f, 0.09f), MaterialOverride = _green, Scale = new Vector3(0.01f, 1, 1) };
        board.AddChild(_bar[k]);
        _mark[k] = new MeshInstance3D { Name = "Request", Mesh = new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.2f, Height = 0.05f, Material = _brick }, Position = new Vector3(0.78f, 0.5f, 0.08f), Rotation = new Vector3(MathF.PI / 2f, 0, 0), Visible = false };
        board.AddChild(_mark[k]);
        _root!.AddChild(s);
        _sign[k] = s;
    }

    private Texture2D? Icon(Good g)
    {
        int gi = (int)g;
        if (gi < 0 || gi >= _goodIcon.Length) return null;
        return _goodIcon[gi] ??= TownHud.IconOr("good-" + g.ToString().ToLowerInvariant(), "good-grain");
    }

    public void Frame(Town t, float delta)
    {
        var rp = t.RiverPlan;
        if (rp == null || _boats.Course == null) { if (_root != null) _root.Visible = false; return; }
        if (!ReferenceEquals(rp, _plan) || _root == null) BuildQuay(t, rp);
        bool given = t.RiverPlotGiven(rp.PlotOf(RiverPlotKind.Landing).Id);
        _reveal = given ? Math.Min(1f, _reveal + delta * 2f) : 0f;
        _root!.Visible = _reveal > 0;
        if (!given) return;
        _root.Scale = new Vector3(1, Math.Max(0.05f, _reveal), 1);
        // Night 6 (review): the quay shows the berths the town has: one berth's length until the second is bought,
        // then it grows to two (the crane moves to stand between them).
        float growTo = t.RiverTrackLevel(ShopItemKind.Berth) >= 1 ? 1f : 0f;
        _grow = _grow < 0 ? growTo : Mathf.MoveToward(_grow, growTo, delta * 0.5f);
        if (_deck != null)
        {
            _deck.Scale = new Vector3(1, 1, 0.5f + 0.5f * _grow);
            _deck.Position = new Vector3(_deck.Position.X, 0, _cz - 4.5f * (1 - _grow));
        }
        if (_crane != null) _crane.Position = _craneAt + new Vector3(0, 0, -2.0f * (1 - _grow));
        if (_sign[1] != null) _sign[1]!.Scale = Vector3.One * SignScale * Math.Max(0.01f, Math.Clamp(_grow * 2 - 1, 0, 1));
        Signs(t, delta);
        SignTip(t);
        Yard(t, delta);
        BerthStacks(t, delta);
        CraneFrame(t, delta);
    }

    private void Signs(Town t, float delta)
    {
        for (int k = 0; k < 2; k++)
        {
            if (_sign[k] == null) continue;
            int i = BoatFor(t, k);
            float want = 0;
            if (i >= 0)
            {
                var v = t.Boat(i);
                if (v.Good != _signGood[k] || v.Id != _signBoat[k])
                {
                    _signGood[k] = v.Good; _signBoat[k] = v.Id;
                    var tex = Icon(v.Good);
                    _icon[k]!.Texture = tex;
                    if (tex != null) _icon[k]!.PixelSize = 1.05f / Math.Max(1, tex.GetHeight());
                    _mark[k]!.Visible = v.Request;
                }
                want = v.Want > 0 ? Math.Min(1f, v.Loaded / (float)v.Want) : 0;
                double f = v.PatienceMax > 0 ? v.Patience / v.PatienceMax : 1;
                var m = v.Phase != BoatPhase.Moored || f > 0.5 ? _green : f > 0.25 ? _thatch : _brick;
                if (_bar[k]!.MaterialOverride != m) _bar[k]!.MaterialOverride = m;
            }
            _signA[k] = Mathf.MoveToward(_signA[k], i >= 0 ? 1f : 0f, delta * 2.5f);
            _icon[k]!.Modulate = new Color(1, 1, 1, _signA[k]);
            _barShown[k] = i >= 0 ? Mathf.MoveToward(_barShown[k], want, delta * 1.5f) : Mathf.MoveToward(_barShown[k], 0, delta * 2f);
            _bar[k]!.Scale = new Vector3(Math.Max(0.01f, _barShown[k]), 1, 1);
            _bar[k]!.Position = new Vector3(-0.95f * (1 - _barShown[k]), -0.52f, 0.09f);
        }
    }

    /// <summary>A stack for each good a boat at the landing or coming to it wants (and grain, the first good).</summary>
    private readonly float[] _pulse = new float[6];
    /// <summary>For tests: deliveries to the landing seen set down on their stack.</summary>
    public long SetDown { get; private set; }

    private void Yard(Town t, float delta)
    {
        // A villager's delivery to the landing (TownEventKind.LandingDelivery) is set down on its good's stack: the
        // stack settles under it (a short bump). The villagers' own arc does not reach a river plot (WorkSites knows
        // only the first age's plots), so the load is seen arriving here, not flying here.
        var ev = _drv.Events;
        for (int e = 0; e < ev.Count; e++)
            if (ev[e].Kind == TownEventKind.LandingDelivery && (int)ev[e].Good >= 0 && (int)ev[e].Good < _pulse.Length) { _pulse[(int)ev[e].Good] = 1f; SetDown++; }
        for (int g = 0; g < _stack.Length; g++)
        {
            var s = _stack[g];
            if (s == null) continue;
            bool want = g == (int)Good.Grain;
            for (int i = 0; i < t.BoatCount && !want; i++)
            {
                var v = t.Boat(i);
                if ((int)v.Good == g && v.Phase is BoatPhase.Arriving or BoatPhase.Moored or BoatPhase.Waiting) want = true;
            }
            _stackA[g] = Mathf.MoveToward(_stackA[g], want ? 1f : 0f, delta * 1.5f);
            s.Visible = _stackA[g] > 0.01f;
            _pulse[g] = Math.Max(0, _pulse[g] - delta * 4f);
            float bump = 1f + 0.12f * MathF.Sin(MathF.PI * _pulse[g]);
            s.Scale = new Vector3(1f, bump, 1f) * Math.Max(0.01f, 0.8f * _stackA[g]);
        }
    }

    /// <summary>Where villagers set down a good in the yard (metres in the map's frame).</summary>
    public Vector3 StackAt(Good g) => (int)g >= 0 && (int)g < _stackAt.Length ? _stackAt[(int)g] : default;
}
