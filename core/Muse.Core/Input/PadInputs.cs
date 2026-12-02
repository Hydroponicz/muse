namespace Muse.Core.Input;

/// <summary>
/// Gamepad buttons by physical position (SDL layout). Values match Godot's
/// JoyButton enum so the engine layer can cast directly.
/// </summary>
public enum PadButton
{
    South = 0,      // PS Cross, Xbox A, Nintendo B
    East = 1,       // PS Circle, Xbox B, Nintendo A
    West = 2,       // PS Square, Xbox X, Nintendo Y
    North = 3,      // PS Triangle, Xbox Y, Nintendo X
    Back = 4,       // PS Create/Share, Xbox View, Nintendo Minus
    Guide = 5,
    Start = 6,      // PS Options, Xbox Menu, Nintendo Plus
    LeftStick = 7,
    RightStick = 8,
    LeftShoulder = 9,
    RightShoulder = 10,
    DPadUp = 11,
    DPadDown = 12,
    DPadLeft = 13,
    DPadRight = 14,
    Misc1 = 15,
    Paddle1 = 16,
    Paddle2 = 17,
    Paddle3 = 18,
    Paddle4 = 19,
    Touchpad = 20,
}

/// <summary>Gamepad axes. Values match Godot's JoyAxis enum.</summary>
public enum PadAxis
{
    LeftX = 0,
    LeftY = 1,
    RightX = 2,
    RightY = 3,
    LeftTrigger = 4,
    RightTrigger = 5,
}

public enum MouseInput
{
    Left,
    Right,
    Middle,
    WheelUp,
    WheelDown,
    /// <summary>Moving the mouse (camera look).</summary>
    Move,
}
