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

    /// <summary>Minimum mouse movement (pixels in one event) that counts as using the mouse.</summary>
    public float MouseMotionThreshold { get; init; } = 6f;

    public DeviceFamily Active { get; private set; } = DeviceFamily.KeyboardMouse;

    /// <summary>Engine device id of the active gamepad, or -1 for keyboard & mouse.</summary>
    public int ActiveDeviceId { get; private set; } = -1;

    public event Action<DeviceFamily>? Changed;

    public bool ReportKeyOrMouseButton() => Set(DeviceFamily.KeyboardMouse, -1);

    public bool ReportMouseMotion(float pixels) =>
        pixels >= MouseMotionThreshold && Set(DeviceFamily.KeyboardMouse, -1);

    public bool ReportPadButton(DeviceFamily family, int deviceId) => Set(family, deviceId);

    public bool ReportPadAxis(DeviceFamily family, int deviceId, float value) =>
        MathF.Abs(value) >= AnalogThreshold && Set(family, deviceId);

    private bool Set(DeviceFamily family, int deviceId)
    {
        var familyChanged = family != Active;
        Active = family;
        ActiveDeviceId = deviceId;
        if (familyChanged)
            Changed?.Invoke(family);
        return familyChanged;
    }
}
