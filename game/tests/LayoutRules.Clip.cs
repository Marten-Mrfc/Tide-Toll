using System;
using Godot;

namespace TideToll.Game.Tests;

/// <summary>
/// Review of n7 step 3, item 1 (a ledger line cut in half at 720 and 150 percent, its descenders shaved at 1080, while
/// rule 3-text passed): rule 3-text measured a label's text against the label's own box with 2 px to spare and never
/// asked what clips the label. Rule 3-clip: the block of text a label draws (its lines' height, placed by its vertical
/// alignment; its width up to the box, a label meant to be cut ends in an ellipsis inside the box) must lie inside the
/// label's box when the label clips its text, and inside every ancestor that clips its children (the ledger's sections,
/// the shop, buttons), to within half a pixel. A label given less height than its text needs fails here.
/// </summary>
public static partial class LayoutRules
{
    public static string? TextClipped(Label l)
    {
        var f = l.GetThemeFont("font");
        int px = l.GetThemeFontSize("font_size");
        int lines = Math.Max(1, l.AutowrapMode == TextServer.AutowrapMode.Off ? l.Text.Split('\n').Length
            : Mathf.RoundToInt(f.GetMultilineStringSize(l.Text, HorizontalAlignment.Left, l.Size.X, px).Y / Math.Max(1f, f.GetHeight(px))));
        if (l.MaxLinesVisible > 0) lines = Math.Min(lines, l.MaxLinesVisible);
        float h = lines * f.GetHeight(px) + (lines - 1) * l.GetThemeConstant("line_spacing");
        var r = l.GetGlobalRect();
        float top = l.VerticalAlignment switch
        {
            VerticalAlignment.Top => r.Position.Y,
            VerticalAlignment.Bottom => r.End.Y - h,
            _ => r.Position.Y + (r.Size.Y - h) / 2f,
        };
        float w = 0;
        foreach (var line in l.Text.Split('\n')) w = Math.Max(w, f.GetStringSize(line, HorizontalAlignment.Left, -1, px).X);
        w = Math.Min(w, r.Size.X);
        float left = l.HorizontalAlignment switch
        {
            HorizontalAlignment.Right => r.End.X - w,
            HorizontalAlignment.Center => r.Position.X + (r.Size.X - w) / 2f,
            _ => r.Position.X,
        };
        var text = new Rect2(left, top, w, h);
        if (l.ClipText && !r.Grow(0.5f).Encloses(text)) return $"text {h:0.0} high in its own box {r.Size.Y:0.0} (clipped by the label)";
        for (Node? n = l.GetParent(); n is Control c; n = n.GetParent())
        {
            if (!c.ClipContents) continue;
            var cr = c.GetGlobalRect();
            if (!cr.Grow(0.5f).Encloses(text)) return $"text {text} cut by {c.Name} {cr}";
        }
        return null;
    }
}
