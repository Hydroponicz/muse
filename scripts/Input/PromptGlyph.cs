using Godot;
using Muse.Core.Input;

namespace Muse.InputSystem;

/// <summary>
/// Shows the button prompt for an input action and updates automatically
/// when the player switches device. Drawn in code (no art files) so it is
/// crisp at any size; can be swapped for icon art later.
/// </summary>
[GlobalClass]
public partial class PromptGlyph : Control
{
    private string _action = "";
    private Glyph? _glyph;

    [Export]
    public string Action
    {
        get => _action;
        set { _action = value; Refresh(); }
    }

    [Export] public int GlyphHeight { get; set; } = 32;

    /// <summary>Force a family instead of following the active device (used by the debug screen).</summary>
    public DeviceFamily? FamilyOverride { get; set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        if (InputDevices.Instance != null)
            InputDevices.Instance.ActiveDeviceChanged += _ => Refresh();
        Refresh();
    }

    public void Refresh()
    {
        if (InputDevices.Instance == null)
            return;
        _glyph = FamilyOverride is { } family
            ? InputDevices.Instance.GlyphFor(_action, family)
            : InputDevices.Instance.GlyphFor(_action);
        CustomMinimumSize = new Vector2(GlyphWidth(), GlyphHeight);
        QueueRedraw();
    }

    private float GlyphWidth()
    {
        if (_glyph is not { } g)
            return GlyphHeight;
        return g.Shape switch
        {
            GlyphShape.FaceButton or GlyphShape.DPad => GlyphHeight,
            GlyphShape.Stick when g.Text.Length <= 2 => GlyphHeight,
            _ => Mathf.Max(GlyphHeight, TextWidth(g.Text) + GlyphHeight * 0.6f),
        };
    }

    private int FontSize => Mathf.RoundToInt(GlyphHeight * 0.45f);
    private static Font Font => ThemeDB.FallbackFont;
    private float TextWidth(string text) => Font.GetStringSize(text, HorizontalAlignment.Left, -1, FontSize).X;

    private static readonly Color Fill = new(0.12f, 0.12f, 0.14f);
    private static readonly Color Edge = new(0.85f, 0.85f, 0.88f);
    private static readonly Color TextColor = new(0.95f, 0.95f, 0.97f);

    private static Color Tint(GlyphColor c) => c switch
    {
        GlyphColor.Blue => new Color(0.45f, 0.65f, 1f),
        GlyphColor.Red => new Color(1f, 0.4f, 0.4f),
        GlyphColor.Pink => new Color(1f, 0.55f, 0.85f),
        GlyphColor.Green => new Color(0.4f, 0.9f, 0.55f),
        GlyphColor.Yellow => new Color(1f, 0.85f, 0.3f),
        _ => TextColor,
    };

    public override void _Draw()
    {
        if (_glyph is not { } g)
        {
            DrawCenteredText("?", new Rect2(Vector2.Zero, CustomMinimumSize), TextColor);
            return;
        }
        var rect = new Rect2(Vector2.Zero, CustomMinimumSize);
        var h = GlyphHeight;
        switch (g.Shape)
        {
            case GlyphShape.FaceButton:
                DrawFaceButton(g, rect);
                break;
            case GlyphShape.Stick:
                if (rect.Size.X <= h)
                {
                    DrawCircle(rect.GetCenter(), h * 0.46f, Fill);
                    DrawArc(rect.GetCenter(), h * 0.46f, 0, Mathf.Tau, 32, Edge, 2f, true);
                }
                else
                {
                    DrawBox(rect, h * 0.5f);
                }
                DrawCenteredText(g.Text, rect, TextColor);
                break;
            case GlyphShape.DPad:
                DrawDPad(g.Text, rect);
                break;
            case GlyphShape.Shoulder:
                DrawBox(rect, h * 0.2f);
                DrawCenteredText(g.Text, rect, TextColor);
                break;
            case GlyphShape.Trigger:
                DrawBox(rect, h * 0.2f, topRadius: h * 0.45f);
                DrawCenteredText(g.Text, rect, TextColor);
                break;
            case GlyphShape.Pill:
                DrawBox(rect, h * 0.5f);
                DrawCenteredText(g.Text, rect, TextColor);
                break;
            case GlyphShape.Mouse:
                DrawBox(rect, h * 0.3f);
                DrawCenteredText(g.Text, rect, TextColor);
                break;
            default: // KeyCap
                DrawBox(rect, h * 0.15f, shadow: true);
                DrawCenteredText(g.Text, rect, TextColor);
                break;
        }
    }

    private void DrawFaceButton(Glyph g, Rect2 rect)
    {
        var c = rect.GetCenter();
        var r = GlyphHeight * 0.46f;
        var tint = Tint(g.Color);
        DrawCircle(c, r, Fill);
        DrawArc(c, r, 0, Mathf.Tau, 40, tint, 2f, true);
        var s = r * 0.45f;
        var w = Mathf.Max(2f, GlyphHeight * 0.08f);
        switch (g.Symbol)
        {
            case GlyphSymbol.Cross:
                DrawLine(c + new Vector2(-s, -s), c + new Vector2(s, s), tint, w, true);
                DrawLine(c + new Vector2(-s, s), c + new Vector2(s, -s), tint, w, true);
                break;
            case GlyphSymbol.Circle:
                DrawArc(c, s, 0, Mathf.Tau, 32, tint, w, true);
                break;
            case GlyphSymbol.Square:
                DrawRect(new Rect2(c - new Vector2(s, s) * 0.9f, new Vector2(s, s) * 1.8f), tint, false, w);
                break;
            case GlyphSymbol.Triangle:
                var top = c + new Vector2(0, -s);
                var left = c + new Vector2(-s, s * 0.75f);
                var right = c + new Vector2(s, s * 0.75f);
                DrawPolyline(new[] { top, right, left, top }, tint, w, true);
                break;
            default:
                DrawCenteredText(g.Text, rect, tint);
                break;
        }
    }

    private void DrawDPad(string direction, Rect2 rect)
    {
        var c = rect.GetCenter();
        var arm = GlyphHeight * 0.16f;
        var len = GlyphHeight * 0.46f;
        DrawRect(new Rect2(c.X - arm, c.Y - len, arm * 2, len * 2), Fill);
        DrawRect(new Rect2(c.X - len, c.Y - arm, len * 2, arm * 2), Fill);
        DrawRect(new Rect2(c.X - arm, c.Y - len, arm * 2, len * 2), Edge, false, 1.5f);
        DrawRect(new Rect2(c.X - len, c.Y - arm, len * 2, arm * 2), Edge, false, 1.5f);
        var hl = direction switch
        {
            "Up" => new Rect2(c.X - arm, c.Y - len, arm * 2, len - arm),
            "Down" => new Rect2(c.X - arm, c.Y + arm, arm * 2, len - arm),
            "Left" => new Rect2(c.X - len, c.Y - arm, len - arm, arm * 2),
            _ => new Rect2(c.X + arm, c.Y - arm, len - arm, arm * 2),
        };
        DrawRect(hl, TextColor);
    }

    private void DrawBox(Rect2 rect, float radius, float? topRadius = null, bool shadow = false)
    {
        var box = new StyleBoxFlat
        {
            BgColor = Fill,
            BorderColor = Edge,
            AntiAliasing = true,
        };
        box.SetBorderWidthAll(2);
        var top = Mathf.RoundToInt(topRadius ?? radius);
        var bottom = Mathf.RoundToInt(radius);
        box.CornerRadiusTopLeft = top;
        box.CornerRadiusTopRight = top;
        box.CornerRadiusBottomLeft = bottom;
        box.CornerRadiusBottomRight = bottom;
        if (shadow)
        {
            box.BorderWidthBottom = 4;
        }
        DrawStyleBox(box, rect.Grow(-1));
    }

    private void DrawCenteredText(string text, Rect2 rect, Color color)
    {
        var size = Font.GetStringSize(text, HorizontalAlignment.Left, -1, FontSize);
        var ascent = Font.GetAscent(FontSize);
        var pos = new Vector2(rect.GetCenter().X - size.X / 2f, rect.GetCenter().Y - size.Y / 2f + ascent);
        DrawString(Font, pos, text, HorizontalAlignment.Left, -1, FontSize, color);
    }
}
