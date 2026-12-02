namespace Muse.Core.Input;

/// <summary>
/// Works out which family a connected gamepad belongs to from the name and
/// USB vendor/product ids the engine reports.
/// </summary>
public static class ControllerClassifier
{
    public const int VendorSony = 0x054C;
    public const int VendorMicrosoft = 0x045E;
    public const int VendorNintendo = 0x057E;
    public const int VendorValve = 0x28DE;
    public const int ProductSteamDeck = 0x1205;
    public const int ProductSteamVirtualGamepad = 0x11FF;

    public static DeviceFamily Classify(string? name, int? vendorId = null, int? productId = null)
    {
        var n = (name ?? string.Empty).ToLowerInvariant();

        // Steam Input's virtual pad presents itself as an Xbox controller.
        if (n.Contains("steam virtual") || (vendorId == VendorValve && productId == ProductSteamVirtualGamepad))
            return DeviceFamily.Xbox;
        if (n.Contains("steam deck") || (vendorId == VendorValve && productId == ProductSteamDeck))
            return DeviceFamily.SteamDeck;
        if (n.Contains("steam controller") || vendorId == VendorValve)
            return DeviceFamily.SteamController;

        if (ContainsAny(n, "dualsense", "dualshock", "playstation", "ps5", "ps4", "ps3", "sony"))
            return DeviceFamily.PlayStation;
        if (ContainsAny(n, "xbox", "xinput", "x-box", "microsoft"))
            return DeviceFamily.Xbox;
        if (ContainsAny(n, "nintendo", "switch", "joy-con", "joycon"))
            return DeviceFamily.Nintendo;

        return vendorId switch
        {
            VendorSony => DeviceFamily.PlayStation,
            VendorMicrosoft => DeviceFamily.Xbox,
            VendorNintendo => DeviceFamily.Nintendo,
            _ => DeviceFamily.Generic,
        };
    }

    private static bool ContainsAny(string haystack, params string[] needles)
    {
        foreach (var needle in needles)
            if (haystack.Contains(needle))
                return true;
        return false;
    }
}
