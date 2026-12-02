using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Muse.Core.Input;

namespace Muse.InputSystem;

/// <summary>
/// Debug screen for the input system: shows the active device, connected
/// gamepads, every action with its prompt and live value, and tests rumble.
///   Next weapon (Wheel / Triangle / Y): preview prompts for another family
///   Fire (LMB / R2 / RT): rumble scaled by trigger pressure
///   Interact (E / Cross / A): short rumble pulse
/// </summary>
public partial class InputTestScreen : Control
{
    private Label _deviceLabel = null!;
    private Label _padsLabel = null!;
    private Label _previewLabel = null!;
    private readonly List<(string Action, PromptGlyph Kbm, PromptGlyph Pad, ProgressBar Value)> _rows = new();
    private DeviceFamily? _preview;

    private static readonly DeviceFamily[] PadFamilies =
        Enum.GetValues<DeviceFamily>().Where(f => f.IsGamepad()).ToArray();

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        var bg = new ColorRect { Color = new Color(0.07f, 0.08f, 0.1f) };
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", 24);
        AddChild(margin);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 10);
        margin.AddChild(root);

        root.AddChild(Header("INPUT TEST"));
        _deviceLabel = new Label();
        _padsLabel = new Label { Modulate = new Color(1, 1, 1, 0.7f) };
        _previewLabel = new Label { Modulate = new Color(1, 0.85f, 0.4f) };
        root.AddChild(_deviceLabel);
        root.AddChild(_padsLabel);
        root.AddChild(_previewLabel);

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddChild(scroll);
        var grid = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 24);
        grid.AddThemeConstantOverride("v_separation", 6);
        scroll.AddChild(grid);

        foreach (var title in new[] { "Action", "Keyboard & Mouse", "Gamepad", "Value" })
            grid.AddChild(new Label { Text = title, Modulate = new Color(1, 1, 1, 0.6f) });

        foreach (var action in DefaultBindings.All)
        {
            grid.AddChild(new Label { Text = action.DisplayName, CustomMinimumSize = new Vector2(220, 0) });
            var kbm = new PromptGlyph { Action = action.Name, FamilyOverride = DeviceFamily.KeyboardMouse };
            var pad = new PromptGlyph { Action = action.Name };
            grid.AddChild(Wrap(kbm));
            grid.AddChild(Wrap(pad));
            var bar = new ProgressBar { MaxValue = 1, ShowPercentage = false, CustomMinimumSize = new Vector2(160, 14), SizeFlagsVertical = SizeFlags.ShrinkCenter };
            grid.AddChild(bar);
            _rows.Add((action.Name, kbm, pad, bar));
        }

        root.AddChild(new Label
        {
            Text = "Next weapon: preview other controller prompts   ·   Fire: rumble (pressure)   ·   Interact: rumble pulse",
            Modulate = new Color(1, 1, 1, 0.6f),
        });

        // Dev: "-- --prompt-family=PlayStation" starts on a given prompt preview (for screenshots).
        foreach (var arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--prompt-family=") && Enum.TryParse<DeviceFamily>(arg["--prompt-family=".Length..], out var f))
                _preview = f;

        InputDevices.Instance.ActiveDeviceChanged += _ => RefreshPadColumn();
        RefreshPadColumn();
    }

    public override void _Process(double delta)
    {
        var devices = InputDevices.Instance;
        _deviceLabel.Text = $"Active device: {devices.ActiveFamily.DisplayName()}" +
                            (devices.ActiveDeviceId >= 0 ? $" (#{devices.ActiveDeviceId})" : "");
        var pads = devices.ConnectedPads().Select(p => $"#{p.Id} \"{p.Name}\" → {p.Family.DisplayName()}").ToList();
        _padsLabel.Text = pads.Count == 0 ? "No gamepads connected" : "Gamepads: " + string.Join("   ", pads);

        foreach (var row in _rows)
            row.Value.Value = Godot.Input.GetActionStrength(row.Action);

        var fire = Godot.Input.GetActionStrength(GameActions.Fire);
        if (fire > 0.05f)
            devices.Rumble(fire * 0.6f, fire, 0.1f);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed(GameActions.NextWeapon))
        {
            var index = _preview is { } p ? Array.IndexOf(PadFamilies, p) + 1 : 0;
            _preview = index < PadFamilies.Length ? PadFamilies[index] : null;
            RefreshPadColumn();
        }
        else if (e.IsActionPressed(GameActions.Interact))
        {
            InputDevices.Instance.Rumble(0.8f, 0.3f, 0.15f, evenOnKeyboard: true);
        }
    }

    private void RefreshPadColumn()
    {
        var family = _preview ?? (InputDevices.Instance.ActiveFamily.IsGamepad()
            ? InputDevices.Instance.ActiveFamily
            : InputDevices.Instance.ConnectedPads().Select(p => p.Family).DefaultIfEmpty(DeviceFamily.Xbox).First());
        _previewLabel.Text = _preview != null
            ? $"Previewing prompts: {family.DisplayName()}"
            : $"Gamepad column shows: {family.DisplayName()} (press Next weapon to preview others)";
        foreach (var row in _rows)
        {
            row.Pad.FamilyOverride = family;
            row.Pad.Refresh();
        }
    }

    private static Control Wrap(Control c)
    {
        var box = new HBoxContainer();
        box.AddChild(c);
        return box;
    }

    private static Label Header(string text)
    {
        var label = new Label { Text = text };
        label.AddThemeFontSizeOverride("font_size", 28);
        return label;
    }
}
