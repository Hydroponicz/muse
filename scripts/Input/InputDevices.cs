using System.Collections.Generic;
using Godot;
using Muse.Core.Debug;
using Muse.Core.Input;
using Muse.Debug;

namespace Muse.InputSystem;

/// <summary>
/// Autoload. Registers the default control scheme, tracks which device the
/// player is using, resolves button prompts for it and drives rumble.
/// Access via <see cref="Instance"/>.
/// </summary>
public partial class InputDevices : Node
{
    public static InputDevices Instance { get; private set; } = null!;

    [Signal]
    public delegate void ActiveDeviceChangedEventHandler(int family);

    private readonly ActiveDeviceTracker _tracker = new();
    private readonly Dictionary<int, DeviceFamily> _padFamilies = new();
    private readonly List<System.IDisposable> _debugCommands = new();

    /// <summary>Global rumble on/off (settings menu later; debug menu now).</summary>
    public bool RumbleEnabled { get; set; } = true;

    /// <summary>Global rumble strength multiplier, 0..1.</summary>
    public float RumbleStrength { get; set; } = 1f;

    public DeviceFamily ActiveFamily => _tracker.Active;
    public int ActiveDeviceId => _tracker.ActiveDeviceId;

    public override void _EnterTree()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always; // keep tracking while paused
        RegisterDefaultBindings();
        _tracker.Changed += f => EmitSignal(SignalName.ActiveDeviceChanged, (int)f);
        Input.JoyConnectionChanged += OnJoyConnectionChanged;
        foreach (var id in Input.GetConnectedJoypads())
            OnJoyConnectionChanged(id, true);
    }

    public override void _Ready()
    {
        var r = DebugCommands.Registry;
        _debugCommands.Add(r.Register(DebugCommand.Toggle("Input", "Rumble",
            () => RumbleEnabled, v => RumbleEnabled = v, "Gamepad vibration on/off")));
        _debugCommands.Add(r.Register(DebugCommand.Slider("Input", "Rumble strength",
            () => RumbleStrength, v => RumbleStrength = v, 0f, 1f, 0.05f)));
        _debugCommands.Add(r.Register(DebugCommand.Action("Input", "Test rumble",
            () => Rumble(0.6f, 1f, 0.4f, evenOnKeyboard: true), "Short rumble on the last-used gamepad")));
        _debugCommands.Add(r.Register(DebugCommand.Action("Input", "List gamepads", () =>
        {
            foreach (var (id, name, family) in ConnectedPads())
                DebugMenu.Instance?.Log($"Gamepad #{id} \"{name}\" -> {family.DisplayName()}");
            if (Input.GetConnectedJoypads().Count == 0)
                DebugMenu.Instance?.Log("No gamepads connected");
        }, "Print connected gamepads to the debug log")));
    }

    public override void _ExitTree()
    {
        Input.JoyConnectionChanged -= OnJoyConnectionChanged;
        foreach (var handle in _debugCommands)
            handle.Dispose();
    }

    public override void _Input(InputEvent e)
    {
        switch (e)
        {
            case InputEventKey { Pressed: true }:
            case InputEventMouseButton { Pressed: true }:
                _tracker.ReportKeyOrMouseButton();
                break;
            case InputEventMouseMotion motion:
                _tracker.ReportMouseMotion(motion.Relative.Length(), Time.GetTicksMsec() / 1000.0);
                break;
            case InputEventJoypadButton { Pressed: true } button:
                _tracker.ReportPadButton(FamilyOf(button.Device), button.Device);
                break;
            case InputEventJoypadMotion axis:
                _tracker.ReportPadAxis(FamilyOf(axis.Device), axis.Device, axis.AxisValue);
                break;
        }
    }

    public DeviceFamily FamilyOf(int device) =>
        _padFamilies.TryGetValue(device, out var family) ? family : ClassifyPad(device);

    /// <summary>All connected gamepads with their detected family (for debug display).</summary>
    public IEnumerable<(int Id, string Name, DeviceFamily Family)> ConnectedPads()
    {
        foreach (var id in Input.GetConnectedJoypads())
            yield return (id, Input.GetJoyName(id), FamilyOf(id));
    }

    /// <summary>
    /// The prompt for an action on the active device, read from the live
    /// input map so it stays correct after rebinding.
    /// </summary>
    public Glyph? GlyphFor(string action) => GlyphFor(action, ActiveFamily);

    public Glyph? GlyphFor(string action, DeviceFamily family)
    {
        if (!InputMap.HasAction(action))
            return null;
        foreach (var ev in InputMap.ActionGetEvents(action))
        {
            var glyph = GlyphForEvent(ev, family);
            if (glyph != null)
                return glyph;
        }
        // Camera look on keyboard & mouse comes from mouse motion, not an input-map event.
        if (family == DeviceFamily.KeyboardMouse && action.StartsWith("look_"))
            return PromptCatalog.ForMouse(MouseInput.Move);
        return null;
    }

    /// <summary>
    /// Rumble the gamepad. weak = high-frequency motor, strong = low-frequency motor.
    /// Gameplay rumble only plays while the player is on a gamepad; <paramref name="evenOnKeyboard"/>
    /// (debug test) uses the last-used or first connected pad regardless.
    /// </summary>
    public void Rumble(float weak, float strong, float seconds, bool evenOnKeyboard = false)
    {
        if (!RumbleEnabled || (!ActiveFamily.IsGamepad() && !evenOnKeyboard))
            return;
        var device = ActiveFamily.IsGamepad() ? ActiveDeviceId : _tracker.LastPadDeviceId;
        var connected = Input.GetConnectedJoypads();
        if (device < 0 || !connected.Contains(device))
            device = connected.Count > 0 ? connected[0] : -1;
        if (device < 0)
            return;
        Input.StartJoyVibration(device,
            Mathf.Clamp(weak * RumbleStrength, 0f, 1f),
            Mathf.Clamp(strong * RumbleStrength, 0f, 1f),
            seconds);
    }

    private static Glyph? GlyphForEvent(InputEvent ev, DeviceFamily family)
    {
        if (family == DeviceFamily.KeyboardMouse)
        {
            return ev switch
            {
                InputEventKey key => PromptCatalog.ForKey(KeyLabel(key)),
                InputEventMouseButton mouse => PromptCatalog.ForMouse(ToMouseInput(mouse.ButtonIndex)),
                _ => null,
            };
        }
        return ev switch
        {
            InputEventJoypadButton b => PromptCatalog.ForButton(family, (PadButton)(int)b.ButtonIndex),
            InputEventJoypadMotion m => PromptCatalog.ForAxis(family, (PadAxis)(int)m.Axis, m.AxisValue),
            _ => null,
        };
    }

    private static string KeyLabel(InputEventKey key)
    {
        var physical = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        // Show what is printed on the player's keyboard (handles AZERTY etc.).
        // (Not available on the headless display server used by CI.)
        var label = DisplayServer.GetName() == "headless" ? Key.None : DisplayServer.KeyboardGetLabelFromPhysical(physical);
        if (label == Key.None)
            label = physical;
        return OS.GetKeycodeString(label);
    }

    private static MouseInput ToMouseInput(MouseButton button) => button switch
    {
        MouseButton.Right => MouseInput.Right,
        MouseButton.Middle => MouseInput.Middle,
        MouseButton.WheelUp => MouseInput.WheelUp,
        MouseButton.WheelDown => MouseInput.WheelDown,
        _ => MouseInput.Left,
    };

    private void OnJoyConnectionChanged(long device, bool connected)
    {
        var id = (int)device;
        if (connected)
        {
            _padFamilies[id] = ClassifyPad(id);
            GD.Print($"[Input] Gamepad {id} connected: \"{Input.GetJoyName(id)}\" -> {_padFamilies[id].DisplayName()}");
        }
        else
        {
            _padFamilies.Remove(id);
            GD.Print($"[Input] Gamepad {id} disconnected");
        }
    }

    private static DeviceFamily ClassifyPad(int device)
    {
        var info = Input.GetJoyInfo(device);
        return ControllerClassifier.Classify(Input.GetJoyName(device), ReadInt(info, "vendor_id"), ReadInt(info, "product_id"));
    }

    private static int? ReadInt(Godot.Collections.Dictionary info, string key)
    {
        if (!info.ContainsKey(key))
            return null;
        var text = info[key].ToString();
        if (int.TryParse(text, out var value))
            return value;
        if (text.StartsWith("0x") && int.TryParse(text[2..], System.Globalization.NumberStyles.HexNumber, null, out value))
            return value;
        return null;
    }

    private static void RegisterDefaultBindings()
    {
        // Menus: Godot's built-in ui_* actions don't press/cancel with gamepad face buttons by default.
        AddPadButtonIfMissing("ui_accept", JoyButton.A);   // Cross / A
        AddPadButtonIfMissing("ui_cancel", JoyButton.B);   // Circle / B

        foreach (var action in DefaultBindings.All)
        {
            if (InputMap.HasAction(action.Name))
                InputMap.EraseAction(action.Name);
            InputMap.AddAction(action.Name, action.Deadzone);
            foreach (var binding in action.Bindings)
                InputMap.ActionAddEvent(action.Name, ToEvent(binding));
        }
    }

    private static InputEvent ToEvent(Binding binding) => binding switch
    {
        KeyBinding k => new InputEventKey { PhysicalKeycode = ParseKey(k.Key) },
        MouseBinding m => new InputEventMouseButton { ButtonIndex = m.Button switch
        {
            MouseInput.Right => MouseButton.Right,
            MouseInput.Middle => MouseButton.Middle,
            MouseInput.WheelUp => MouseButton.WheelUp,
            MouseInput.WheelDown => MouseButton.WheelDown,
            _ => MouseButton.Left,
        } },
        // Device -1 = respond to any connected gamepad.
        PadButtonBinding b => new InputEventJoypadButton { ButtonIndex = (JoyButton)(int)b.Button, Device = -1 },
        PadAxisBinding a => new InputEventJoypadMotion { Axis = (JoyAxis)(int)a.Axis, AxisValue = a.Direction, Device = -1 },
        _ => throw new System.ArgumentException($"Unknown binding {binding}"),
    };

    private static void AddPadButtonIfMissing(string action, JoyButton button)
    {
        if (!InputMap.HasAction(action))
            return;
        foreach (var ev in InputMap.ActionGetEvents(action))
            if (ev is InputEventJoypadButton b && b.ButtonIndex == button)
                return;
        InputMap.ActionAddEvent(action, new InputEventJoypadButton { ButtonIndex = button, Device = -1 });
    }

    private static Key ParseKey(string name)
    {
        var key = OS.FindKeycodeFromString(name);
        if (key == Key.None)
            GD.PushError($"[Input] Unknown key name in default bindings: {name}");
        return key;
    }
}
