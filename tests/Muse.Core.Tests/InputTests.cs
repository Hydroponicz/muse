using Muse.Core.Input;
using Xunit;

namespace Muse.Core.Tests;

public class ControllerClassifierTests
{
    [Theory]
    [InlineData("PS5 Controller", DeviceFamily.PlayStation)]
    [InlineData("DualSense Wireless Controller", DeviceFamily.PlayStation)]
    [InlineData("PS4 Controller", DeviceFamily.PlayStation)]
    [InlineData("Xbox Series X Controller", DeviceFamily.Xbox)]
    [InlineData("XInput Gamepad (GLFW)", DeviceFamily.Xbox)]
    [InlineData("Nintendo Switch Pro Controller", DeviceFamily.Nintendo)]
    [InlineData("Steam Deck", DeviceFamily.SteamDeck)]
    [InlineData("Steam Controller", DeviceFamily.SteamController)]
    [InlineData("Steam Virtual Gamepad", DeviceFamily.Xbox)]
    [InlineData("8BitDo Ultimate", DeviceFamily.Generic)]
    [InlineData("", DeviceFamily.Generic)]
    public void ClassifiesByName(string name, DeviceFamily expected) =>
        Assert.Equal(expected, ControllerClassifier.Classify(name));

    [Fact]
    public void FallsBackToVendorId() =>
        Assert.Equal(DeviceFamily.PlayStation, ControllerClassifier.Classify("Wireless Controller", ControllerClassifier.VendorSony));

    [Fact]
    public void SteamVirtualPadByIdIsXbox() =>
        Assert.Equal(DeviceFamily.Xbox, ControllerClassifier.Classify("Gamepad", ControllerClassifier.VendorValve, ControllerClassifier.ProductSteamVirtualGamepad));
}

public class PromptCatalogTests
{
    [Fact]
    public void SouthButtonDiffersPerFamily()
    {
        Assert.Equal(GlyphSymbol.Cross, PromptCatalog.ForButton(DeviceFamily.PlayStation, PadButton.South).Symbol);
        Assert.Equal("A", PromptCatalog.ForButton(DeviceFamily.Xbox, PadButton.South).Text);
        Assert.Equal("B", PromptCatalog.ForButton(DeviceFamily.Nintendo, PadButton.South).Text);
        Assert.Equal("A", PromptCatalog.ForButton(DeviceFamily.Generic, PadButton.South).Text);
    }

    [Fact]
    public void TriggersUseFamilyNames()
    {
        Assert.Equal("R2", PromptCatalog.ForAxis(DeviceFamily.PlayStation, PadAxis.RightTrigger, 1).Text);
        Assert.Equal("RT", PromptCatalog.ForAxis(DeviceFamily.Xbox, PadAxis.RightTrigger, 1).Text);
        Assert.Equal("ZR", PromptCatalog.ForAxis(DeviceFamily.Nintendo, PadAxis.RightTrigger, 1).Text);
        Assert.Equal("R2", PromptCatalog.ForAxis(DeviceFamily.SteamDeck, PadAxis.RightTrigger, 1).Text);
    }

    [Fact]
    public void EveryFamilyHasAGlyphForEveryButton()
    {
        foreach (var family in Enum.GetValues<DeviceFamily>())
        foreach (var button in Enum.GetValues<PadButton>())
            Assert.False(string.IsNullOrEmpty(PromptCatalog.ForButton(family, button).Text));
    }
}

public class ActiveDeviceTrackerTests
{
    [Fact]
    public void StartsOnKeyboardMouse() =>
        Assert.Equal(DeviceFamily.KeyboardMouse, new ActiveDeviceTracker().Active);

    [Fact]
    public void PadButtonSwitchesAndRaisesEventOnce()
    {
        var tracker = new ActiveDeviceTracker();
        var raised = 0;
        tracker.Changed += _ => raised++;
        Assert.True(tracker.ReportPadButton(DeviceFamily.PlayStation, 0));
        Assert.False(tracker.ReportPadButton(DeviceFamily.PlayStation, 0));
        Assert.Equal(1, raised);
        Assert.Equal(0, tracker.ActiveDeviceId);
    }

    [Fact]
    public void SmallStickDriftDoesNotSwitch()
    {
        var tracker = new ActiveDeviceTracker();
        Assert.False(tracker.ReportPadAxis(DeviceFamily.Xbox, 0, 0.1f));
        Assert.Equal(DeviceFamily.KeyboardMouse, tracker.Active);
        Assert.True(tracker.ReportPadAxis(DeviceFamily.Xbox, 0, -0.9f));
    }

    [Fact]
    public void MouseBumpDoesNotSwitchBack()
    {
        var tracker = new ActiveDeviceTracker();
        tracker.ReportPadButton(DeviceFamily.Xbox, 3);
        // A bump: a few events adding up to ~40 px.
        for (var i = 0; i < 4; i++)
            Assert.False(tracker.ReportMouseMotion(10f, i * 0.016));
        Assert.Equal(DeviceFamily.Xbox, tracker.Active);
        // Slow drift spread over seconds never adds up either.
        for (var i = 0; i < 20; i++)
            Assert.False(tracker.ReportMouseMotion(15f, 1 + i * 0.5));
        Assert.Equal(DeviceFamily.Xbox, tracker.Active);
    }

    [Fact]
    public void DeliberateMouseMovementSwitches()
    {
        var tracker = new ActiveDeviceTracker();
        tracker.ReportPadButton(DeviceFamily.Xbox, 3);
        var switched = false;
        for (var i = 0; i < 10 && !switched; i++)
            switched = tracker.ReportMouseMotion(25f, i * 0.016);
        Assert.True(switched);
        Assert.Equal(-1, tracker.ActiveDeviceId);
        Assert.Equal(3, tracker.LastPadDeviceId);
    }
}

public class DefaultBindingsTests
{
    [Fact]
    public void ActionNamesAreUnique()
    {
        var names = DefaultBindings.All.Select(a => a.Name).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [Fact]
    public void EveryActionHasAGamepadBinding() =>
        Assert.All(DefaultBindings.All, a =>
            Assert.Contains(a.Bindings, b => b is PadButtonBinding or PadAxisBinding));

    [Fact]
    public void EveryNonLookActionHasAKeyboardOrMouseBinding() =>
        Assert.All(DefaultBindings.All.Where(a => !a.Name.StartsWith("look_")), a =>
            Assert.Contains(a.Bindings, b => b is KeyBinding or MouseBinding));

    [Fact]
    public void NoTwoActionsShareAPadButton()
    {
        var buttons = DefaultBindings.All.SelectMany(a => a.Bindings.OfType<PadButtonBinding>()).Select(b => b.Button).ToList();
        Assert.Equal(buttons.Count, buttons.Distinct().Count());
    }

    [Fact]
    public void NoTwoActionsShareAKey()
    {
        var keys = DefaultBindings.All.SelectMany(a => a.Bindings.OfType<KeyBinding>()).Select(b => b.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
    }
}
