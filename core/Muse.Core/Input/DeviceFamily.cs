namespace Muse.Core.Input;

/// <summary>
/// The kind of input device, used to pick button-prompt symbols and
/// device-specific features (e.g. DualSense haptics).
/// </summary>
public enum DeviceFamily
{
    KeyboardMouse,
    PlayStation,
    Xbox,
    Nintendo,
    SteamDeck,
    SteamController,
    /// <summary>Unknown gamepad. Shown with Xbox-style prompts (the most common layout).</summary>
    Generic,
}

public static class DeviceFamilyExtensions
{
    public static bool IsGamepad(this DeviceFamily family) => family != DeviceFamily.KeyboardMouse;

    public static string DisplayName(this DeviceFamily family) => family switch
    {
        DeviceFamily.KeyboardMouse => "Keyboard & Mouse",
        DeviceFamily.PlayStation => "PlayStation Controller",
        DeviceFamily.Xbox => "Xbox Controller",
        DeviceFamily.Nintendo => "Nintendo Controller",
        DeviceFamily.SteamDeck => "Steam Deck",
        DeviceFamily.SteamController => "Steam Controller",
        _ => "Gamepad",
    };
}
