namespace Muse.Core.Input;

public enum GlyphShape
{
    KeyCap,
    Mouse,
    FaceButton,
    Shoulder,
    Trigger,
    Stick,
    DPad,
    Pill,
}

public enum GlyphSymbol
{
    None,
    Cross,
    Circle,
    Square,
    Triangle,
}

public enum GlyphColor
{
    Neutral,
    Blue,
    Red,
    Pink,
    Green,
    Yellow,
}

/// <summary>
/// Engine-independent description of a button prompt. The Godot layer draws
/// it; later this can map to icon art without changing callers.
/// </summary>
public readonly record struct Glyph(
    GlyphShape Shape,
    string Text,
    GlyphSymbol Symbol = GlyphSymbol.None,
    GlyphColor Color = GlyphColor.Neutral);
