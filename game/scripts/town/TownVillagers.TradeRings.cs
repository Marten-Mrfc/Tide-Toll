using System;
using Godot;
using TideToll.Sim.Town;

namespace TideToll.Game;

/// <summary>
/// n7 trades: hovering a line of the Trades card rings that trade's members on the map (one MultiMesh). The rings fade in
/// over 0.1 s; a change from one trade to another fades the old rings out first. Review of step 3, item 3 (and the first
/// age's review, item 11): a straw ring with a 1 px Ink line outside it, so it shows on grass, road and field; the straw
/// band at least <see cref="RingMinPx"/> canvas pixels wide at every zoom, canvas and interface size, and wider when the
/// view is close (its width in the world, 0.18 model units, once that is wider on screen). The widths are set per frame
/// in the ring's shader (an annulus whose radial coordinate the shader places), never by rebuilding the mesh.
/// </summary>
public partial class TownVillagers
{
    /// <summary>The trade whose members are ringed (-1 none; else (int)Trade, 0 the Helpers); set by the interface.</summary>
    public int HoverTrade = -1;
    /// <summary>The camera, to size the rings on screen (set by Main once the camera exists).</summary>
    public CameraRig? Rig;
    public const float RingMinPx = 2.5f, RingInkPx = 1f, RingInner = 0.98f, RingWorldWidth = 0.18f;
    private MultiMeshInstance3D _tradeRings = null!;
    private ShaderMaterial _tradeMat = null!;
    private int _tradeShown = -1;
    private float _tradeA;
    private static readonly StringName PWidth = "width", PInk = "ink_from", PAlpha = "alpha";
    /// <summary>Opacity of the trade rings, how many are drawn, and the straw band's and the ink line's width on screen
    /// (canvas pixels) in the last frame (tests).</summary>
    public float TradeRingAlpha => _tradeA;
    public int TradeRingsDrawn { get; private set; }
    public int TradeRingsFor => _tradeA > 0.001f ? _tradeShown : -1;
    public float TradeRingStrawPx { get; private set; }
    public float TradeRingInkPx { get; private set; }

    private const string RingShader = @"
shader_type spatial;
render_mode unshaded, cull_disabled, depth_test_disabled, blend_mix;
uniform float inner = 0.98;
uniform float width = 0.18;
uniform float ink_from = 0.8;
uniform float alpha = 1.0;
uniform vec4 straw : source_color;
uniform vec4 ink : source_color;
varying float across;
void vertex() {
    across = UV.x;
    float r = inner + UV.x * width;
    VERTEX = vec3(VERTEX.x * r, VERTEX.y, VERTEX.z * r);
}
void fragment() {
    vec4 c = across >= ink_from ? ink : straw;
    ALBEDO = c.rgb;
    ALPHA = c.a * alpha;
}";

    private void InitTradeRings()
    {
        _tradeMat = new ShaderMaterial { Shader = new Shader { Code = RingShader }, RenderPriority = 2 };
        _tradeMat.SetShaderParameter("inner", RingInner);
        _tradeMat.SetShaderParameter("straw", new Color(UiKit.Wheat, 0.9f));
        _tradeMat.SetShaderParameter("ink", new Color(UiKit.Ink, 0.9f));
        _tradeRings = new MultiMeshInstance3D
        {
            Name = "TradeRings", Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = _tradeMat,
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, InstanceCount = Capacity, Mesh = UnitAnnulus() },
        };
        AddChild(_tradeRings);
    }

    /// <summary>A flat annulus of unit directions: each vertex's x, z is the direction, UV.x 0 on the inner edge and 1 on
    /// the outer; the shader places the radii.</summary>
    private static ArrayMesh UnitAnnulus()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int seg = 40;
        for (int i = 0; i < seg; i++)
        {
            float a0 = i * MathF.Tau / seg, a1 = (i + 1) * MathF.Tau / seg;
            var d0 = new Vector3(MathF.Cos(a0), 0, MathF.Sin(a0)); var d1 = new Vector3(MathF.Cos(a1), 0, MathF.Sin(a1));
            void V(Vector3 d, float u) { st.SetUV(new Vector2(u, 0)); st.AddVertex(d); }
            V(d0, 0); V(d0, 1); V(d1, 1);
            V(d0, 0); V(d1, 1); V(d1, 0);
        }
        return st.Commit();
    }

    private void TradeRingFrame(Town t, float dt, int n)
    {
        int want = HoverTrade;
        // Another trade: the old rings fade out before the new ones fade in.
        bool towards = want >= 0 && want == _tradeShown;
        if (want >= 0 && _tradeShown < 0) { _tradeShown = want; towards = true; }
        _tradeA = Math.Clamp(_tradeA + (towards ? dt : -dt) / 0.1f, 0f, 1f);
        if (_tradeA <= 0f) _tradeShown = want;
        bool show = _tradeA > 0.001f && _tradeShown >= 0 && Rig != null;
        if (_tradeRings.Visible != show) _tradeRings.Visible = show;
        TradeRingsDrawn = 0;
        if (!show) { _tradeRings.Multimesh.VisibleInstanceCount = 0; return; }
        // Canvas pixels per model unit here (the rings' scale is WalkerScale): measured across the view's middle.
        var rig = Rig!;
        if (!rig.PickLocal(GetViewport().GetVisibleRect().Size / 2f, out var mid)) mid = Vector3.Zero;
        float pxPerUnit = rig.LocalToScreen(mid).DistanceTo(rig.LocalToScreen(mid + new Vector3(WalkerScale, 0, 0)));
        pxPerUnit = Math.Max(pxPerUnit, 1e-3f);
        float straw = Math.Max(RingWorldWidth, RingMinPx / pxPerUnit), inkW = RingInkPx / pxPerUnit;
        _tradeMat.SetShaderParameter(PWidth, straw + inkW);
        _tradeMat.SetShaderParameter(PInk, straw / (straw + inkW));
        _tradeMat.SetShaderParameter(PAlpha, _tradeA);
        TradeRingStrawPx = straw * pxPerUnit; TradeRingInkPx = inkW * pxPerUnit;
        var b = Basis.Identity.Scaled(Vector3.One * WalkerScale);
        int c = 0;
        for (int i = 0; i < n; i++)
        {
            if ((int)t.Villager(i).Trade != _tradeShown) continue;
            _tradeRings.Multimesh.SetInstanceTransform(c++, new Transform3D(b, FeetLocal(i) + new Vector3(0, 0.06f, 0)));
        }
        _tradeRings.Multimesh.VisibleInstanceCount = c;
        TradeRingsDrawn = c;
    }
}
