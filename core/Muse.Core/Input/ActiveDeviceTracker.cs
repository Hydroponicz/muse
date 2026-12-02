namespace Muse.Core.Input;

/// <summary>
/// Decides which device the player is "currently using" so prompts can
/// follow them. Small analog noise (stick drift, a bumped mouse) must not
/// flip the prompts back and forth.
/// </summary>
public sealed class ActiveDeviceTracker
{
    /// <summary>Minimum stick/trigger deflection (0..1) that counts as using a gamepad.</summary>
    public float AnalogThreshold { get; init; } = 0.4f;

    /// <summary>
    /// Mouse movement (pixels) that must add up within <see cref="MouseMotionWindow"/>
    /// seconds before it counts as switching to the mouse. Filters out desk bumps.
    /// </summary>
    public float MouseMotionThreshold { get; init; } = 120f;

    public float MouseMotionWindow { get; init; } = 0.35f;

    private float _mouseAccumulated;
    private double _mouseWindowStart = double.NegativeInfinity;

    public DeviceFamily Active { get; private set; } = DeviceFamily.KeyboardMouse;

    /// <summary>Engine device id of the active gamepad, or -1 for keyboard & mouse.</summary>
    public int ActiveDeviceId { get; private set; } = -1;

    public event Action<DeviceFamily>? Changed;

    public bool ReportKeyOrMouseButton() => Set(DeviceFamily.KeyboardMouse, -1);

    /// <param name="pixels">Distance moved in this event.</param>
    /// <param name="timeSeconds">Current time, for the accumulation window.</param>
    public bool ReportMouseMotion(float pixels, double timeSeconds)
    {
        if (Active == DeviceFamily.KeyboardMouse)
            return false;
        if (timeSeconds - _mouseWindowStart > MouseMotionWindow)
        {
            _mouseWindowStart = timeSeconds;
            _mouseAccumulated = 0f;
        }
        _mouseAccumulated += pixels;
        return _mouseAccumulated >= MouseMotionThreshold && Set(DeviceFamily.KeyboardMouse, -1);
    }

    public bool ReportPadButton(DeviceFamily family, int deviceId) => Set(family, deviceId);

    public bool ReportPadAxis(DeviceFamily family, int deviceId, float value) =>
        MathF.Abs(value) >= AnalogThreshold && Set(family, deviceId);

    /// <summary>Last gamepad the player used (stays set while on keyboard & mouse), or -1.</summary>
    public int LastPadDeviceId { get; private set; } = -1;

    private bool Set(DeviceFamily family, int deviceId)
    {
        if (family.IsGamepad())
            LastPadDeviceId = deviceId;
        _mouseAccumulated = 0f;
        _mouseWindowStart = double.NegativeInfinity;
        var familyChanged = family != Active;
        Active = family;
        ActiveDeviceId = deviceId;
        if (familyChanged)
            Changed?.Invoke(family);
        return familyChanged;
    }
}
