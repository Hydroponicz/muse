namespace Muse.Core.Input;

/// <summary>One default binding for an action.</summary>
public abstract record Binding;
public sealed record KeyBinding(string Key) : Binding;
public sealed record MouseBinding(MouseInput Button) : Binding;
public sealed record PadButtonBinding(PadButton Button) : Binding;
public sealed record PadAxisBinding(PadAxis Axis, float Direction) : Binding;

public sealed record ActionDefinition(string Name, string DisplayName, IReadOnlyList<Binding> Bindings, float Deadzone = 0.2f);

/// <summary>
/// Default control scheme. The engine layer registers these at startup;
/// player rebinding (later) edits the engine's input map, not this table.
/// Key names use Godot's key-name strings (e.g. "W", "Shift", "Escape").
/// </summary>
public static class DefaultBindings
{
    public static IReadOnlyList<ActionDefinition> All { get; } = new ActionDefinition[]
    {
        new(GameActions.MoveForward, "Move forward", new Binding[] { new KeyBinding("W"), new PadAxisBinding(PadAxis.LeftY, -1) }),
        new(GameActions.MoveBack, "Move back", new Binding[] { new KeyBinding("S"), new PadAxisBinding(PadAxis.LeftY, 1) }),
        new(GameActions.MoveLeft, "Move left", new Binding[] { new KeyBinding("A"), new PadAxisBinding(PadAxis.LeftX, -1) }),
        new(GameActions.MoveRight, "Move right", new Binding[] { new KeyBinding("D"), new PadAxisBinding(PadAxis.LeftX, 1) }),
        // Mouse look is read directly from mouse motion; these are the stick bindings.
        new(GameActions.LookUp, "Look up", new Binding[] { new PadAxisBinding(PadAxis.RightY, -1) }, 0.1f),
        new(GameActions.LookDown, "Look down", new Binding[] { new PadAxisBinding(PadAxis.RightY, 1) }, 0.1f),
        new(GameActions.LookLeft, "Look left", new Binding[] { new PadAxisBinding(PadAxis.RightX, -1) }, 0.1f),
        new(GameActions.LookRight, "Look right", new Binding[] { new PadAxisBinding(PadAxis.RightX, 1) }, 0.1f),
        new(GameActions.Sprint, "Sprint", new Binding[] { new KeyBinding("Shift"), new PadButtonBinding(PadButton.LeftStick) }),
        new(GameActions.Crouch, "Crouch / Slide", new Binding[] { new KeyBinding("C"), new PadButtonBinding(PadButton.East) }),
        new(GameActions.Aim, "Aim", new Binding[] { new MouseBinding(MouseInput.Right), new PadAxisBinding(PadAxis.LeftTrigger, 1) }, 0.15f),
        new(GameActions.Fire, "Fire", new Binding[] { new MouseBinding(MouseInput.Left), new PadAxisBinding(PadAxis.RightTrigger, 1) }, 0.15f),
        new(GameActions.Reload, "Reload", new Binding[] { new KeyBinding("R"), new PadButtonBinding(PadButton.West) }),
        new(GameActions.Interact, "Interact", new Binding[] { new KeyBinding("E"), new PadButtonBinding(PadButton.South) }),
        new(GameActions.Cover, "Take cover", new Binding[] { new KeyBinding("Q"), new PadButtonBinding(PadButton.RightShoulder) }),
        new(GameActions.SwapShoulder, "Swap shoulder", new Binding[] { new KeyBinding("X"), new PadButtonBinding(PadButton.RightStick) }),
        new(GameActions.NextWeapon, "Next weapon", new Binding[] { new MouseBinding(MouseInput.WheelUp), new PadButtonBinding(PadButton.North) }),
        new(GameActions.VipFollow, "VIP: Follow me", new Binding[] { new KeyBinding("1"), new PadButtonBinding(PadButton.DPadUp) }),
        new(GameActions.VipHold, "VIP: Hold position", new Binding[] { new KeyBinding("2"), new PadButtonBinding(PadButton.DPadLeft) }),
        new(GameActions.VipGetDown, "VIP: Get down", new Binding[] { new KeyBinding("3"), new PadButtonBinding(PadButton.DPadDown) }),
        new(GameActions.Pause, "Pause", new Binding[] { new KeyBinding("Escape"), new PadButtonBinding(PadButton.Start) }),
        new(GameActions.DebugMenu, "Debug menu", new Binding[] { new KeyBinding("F1"), new PadButtonBinding(PadButton.Back) }),
    };
}
