namespace Muse.Core.Input;

/// <summary>
/// Maps a physical input to the prompt the player should see on their
/// current device (e.g. South = Cross on PlayStation, A on Xbox, B on Nintendo).
/// </summary>
public static class PromptCatalog
{
    public static Glyph ForKey(string keyLabel) => new(GlyphShape.KeyCap, keyLabel);

    public static Glyph ForMouse(MouseInput input) => input switch
    {
        MouseInput.Left => new(GlyphShape.Mouse, "LMB"),
        MouseInput.Right => new(GlyphShape.Mouse, "RMB"),
        MouseInput.Middle => new(GlyphShape.Mouse, "MMB"),
        MouseInput.WheelUp => new(GlyphShape.Mouse, "Wheel Up"),
        MouseInput.WheelDown => new(GlyphShape.Mouse, "Wheel Down"),
        MouseInput.Move => new(GlyphShape.Mouse, "Mouse"),
        _ => new(GlyphShape.Mouse, "Mouse"),
    };

    public static Glyph ForAxis(DeviceFamily family, PadAxis axis, float direction)
    {
        var style = Style(family);
        return axis switch
        {
            PadAxis.LeftTrigger => new(GlyphShape.Trigger, style.LeftTrigger),
            PadAxis.RightTrigger => new(GlyphShape.Trigger, style.RightTrigger),
            PadAxis.LeftX => new(GlyphShape.Stick, "L " + (direction < 0 ? "Left" : "Right")),
            PadAxis.LeftY => new(GlyphShape.Stick, "L " + (direction < 0 ? "Up" : "Down")),
            PadAxis.RightX => new(GlyphShape.Stick, "R " + (direction < 0 ? "Left" : "Right")),
            PadAxis.RightY => new(GlyphShape.Stick, "R " + (direction < 0 ? "Up" : "Down")),
            _ => new(GlyphShape.Stick, "?"),
        };
    }

    public static Glyph ForButton(DeviceFamily family, PadButton button)
    {
        var style = Style(family);
        return button switch
        {
            PadButton.South => style.Face(0),
            PadButton.East => style.Face(1),
            PadButton.West => style.Face(2),
            PadButton.North => style.Face(3),
            PadButton.LeftShoulder => new(GlyphShape.Shoulder, style.LeftShoulder),
            PadButton.RightShoulder => new(GlyphShape.Shoulder, style.RightShoulder),
            PadButton.LeftStick => new(GlyphShape.Stick, style.LeftStickClick),
            PadButton.RightStick => new(GlyphShape.Stick, style.RightStickClick),
            PadButton.DPadUp => new(GlyphShape.DPad, "Up"),
            PadButton.DPadDown => new(GlyphShape.DPad, "Down"),
            PadButton.DPadLeft => new(GlyphShape.DPad, "Left"),
            PadButton.DPadRight => new(GlyphShape.DPad, "Right"),
            PadButton.Start => new(GlyphShape.Pill, style.Start),
            PadButton.Back => new(GlyphShape.Pill, style.Back),
            PadButton.Guide => new(GlyphShape.Pill, style.Guide),
            PadButton.Touchpad => new(GlyphShape.Pill, "Touchpad"),
            PadButton.Misc1 => new(GlyphShape.Pill, family == DeviceFamily.PlayStation ? "Mute" : "Share"),
            PadButton.Paddle1 => new(GlyphShape.Pill, family == DeviceFamily.SteamDeck ? "R4" : "P1"),
            PadButton.Paddle2 => new(GlyphShape.Pill, family == DeviceFamily.SteamDeck ? "L4" : "P2"),
            PadButton.Paddle3 => new(GlyphShape.Pill, family == DeviceFamily.SteamDeck ? "R5" : "P3"),
            PadButton.Paddle4 => new(GlyphShape.Pill, family == DeviceFamily.SteamDeck ? "L5" : "P4"),
            _ => new(GlyphShape.Pill, button.ToString()),
        };
    }

    private sealed record PadStyle(
        Glyph[] FaceButtons, // South, East, West, North
        string LeftShoulder, string RightShoulder,
        string LeftTrigger, string RightTrigger,
        string LeftStickClick, string RightStickClick,
        string Start, string Back, string Guide)
    {
        public Glyph Face(int i) => FaceButtons[i];
    }

    private static readonly PadStyle PlayStationStyle = new(
        new Glyph[]
        {
            new(GlyphShape.FaceButton, "Cross", GlyphSymbol.Cross, GlyphColor.Blue),
            new(GlyphShape.FaceButton, "Circle", GlyphSymbol.Circle, GlyphColor.Red),
            new(GlyphShape.FaceButton, "Square", GlyphSymbol.Square, GlyphColor.Pink),
            new(GlyphShape.FaceButton, "Triangle", GlyphSymbol.Triangle, GlyphColor.Green),
        },
        "L1", "R1", "L2", "R2", "L3", "R3", "Options", "Create", "PS");

    private static readonly PadStyle XboxStyle = new(
        new Glyph[]
        {
            new(GlyphShape.FaceButton, "A", Color: GlyphColor.Green),
            new(GlyphShape.FaceButton, "B", Color: GlyphColor.Red),
            new(GlyphShape.FaceButton, "X", Color: GlyphColor.Blue),
            new(GlyphShape.FaceButton, "Y", Color: GlyphColor.Yellow),
        },
        "LB", "RB", "LT", "RT", "LS", "RS", "Menu", "View", "Xbox");

    // Nintendo swaps letters: the bottom button is B, the right button is A.
    private static readonly PadStyle NintendoStyle = new(
        new Glyph[]
        {
            new(GlyphShape.FaceButton, "B"),
            new(GlyphShape.FaceButton, "A"),
            new(GlyphShape.FaceButton, "Y"),
            new(GlyphShape.FaceButton, "X"),
        },
        "L", "R", "ZL", "ZR", "L Stick", "R Stick", "+", "-", "Home");

    private static readonly PadStyle SteamDeckStyle = XboxStyle with
    {
        LeftShoulder = "L1", RightShoulder = "R1",
        LeftTrigger = "L2", RightTrigger = "R2",
        LeftStickClick = "L3", RightStickClick = "R3",
        Start = "Menu", Back = "View", Guide = "Steam",
    };

    private static readonly PadStyle SteamControllerStyle = XboxStyle with
    {
        LeftStickClick = "Stick", RightStickClick = "R Pad",
        Start = "Start", Back = "Back", Guide = "Steam",
    };

    private static PadStyle Style(DeviceFamily family) => family switch
    {
        DeviceFamily.PlayStation => PlayStationStyle,
        DeviceFamily.Nintendo => NintendoStyle,
        DeviceFamily.SteamDeck => SteamDeckStyle,
        DeviceFamily.SteamController => SteamControllerStyle,
        _ => XboxStyle,
    };
}
