using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Muse.Core.Debug;
using Muse.Core.Input;
using Muse.InputSystem;

namespace Muse.Debug;

/// <summary>
/// Autoload. In-game debug menu, usable entirely from a controller
/// (D-pad/stick to move, Cross/A to press, left/right to change sliders)
/// or keyboard & mouse, plus a text console for keyboard users.
/// Opens with the "debug_menu" action (F1 / Create / View).
/// </summary>
public partial class DebugMenu : CanvasLayer
{
    public static DebugMenu Instance { get; private set; } = null!;

    public bool IsOpen => _panel.Visible;
    public bool PauseWhileOpen { get; set; } = true;

    private PanelContainer _panel = null!;
    private VBoxContainer _list = null!;
    private LineEdit _console = null!;
    private RichTextLabel _log = null!;
    private Label _stats = null!;
    private bool _rebuildQueued;
    private bool _pausedBeforeOpen;
    private Godot.Input.MouseModeEnum _mouseBeforeOpen;
    private readonly List<Action> _refreshers = new();
    private readonly List<IDisposable> _ownCommands = new();
    private readonly List<string> _history = new();

    // Hold-to-repeat for gamepad navigation (Godot only auto-repeats keyboard keys).
    private const float RepeatDelay = 0.35f;
    private const float RepeatInterval = 0.07f;
    private string? _heldDirection;
    private float _heldTime;
    private float _nextRepeat;
    private int _historyIndex;

    public override void _EnterTree()
    {
        Instance = this;
        Layer = 100;
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Ready()
    {
        BuildUi();
        RegisterBuiltInCommands();
        DebugCommands.Registry.Changed += QueueRebuild;
        Rebuild();
        _panel.Visible = false;

        // Dev: "-- --open-debug-menu" opens the menu on start (screenshots, quick testing).
        if (OS.GetCmdlineUserArgs().Contains("--open-debug-menu"))
            Callable.From(Open).CallDeferred();
        // Dev: "-- --debug-cmd='player.show_aim_laser on'" runs console commands once the scene is ready.
        var startupCommands = OS.GetCmdlineUserArgs().Where(a => a.StartsWith("--debug-cmd=")).Select(a => a["--debug-cmd=".Length..]).ToList();
        if (startupCommands.Count > 0)
            GetTree().CreateTimer(0.2, processAlways: true).Timeout += () =>
            {
                foreach (var command in startupCommands)
                    Log($"> {command}\n{DebugCommands.Registry.Execute(command)}");
            };
    }

    public override void _ExitTree()
    {
        DebugCommands.Registry.Changed -= QueueRebuild;
        foreach (var handle in _ownCommands)
            handle.Dispose();
    }

    public override void _Input(InputEvent e)
    {
        if (e.IsActionPressed(GameActions.DebugMenu))
        {
            Toggle();
            GetViewport().SetInputAsHandled();
        }
        else if (IsOpen && e.IsActionPressed("ui_cancel"))
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
        else if (IsOpen && _console.HasFocus() && e is InputEventKey { Pressed: true } key)
        {
            if (key.Keycode == Key.Up) { RecallHistory(-1); GetViewport().SetInputAsHandled(); }
            else if (key.Keycode == Key.Down) { RecallHistory(1); GetViewport().SetInputAsHandled(); }
        }
    }

    public override void _Process(double delta)
    {
        if (_stats.Visible)
        {
            var devices = InputDevices.Instance;
            _stats.Text = $"{Engine.GetFramesPerSecond()} FPS\n" +
                          $"{devices.ActiveFamily.DisplayName()}\n" +
                          $"Time scale {Engine.TimeScale:0.##}";
        }
        if (IsOpen)
        {
            foreach (var refresh in _refreshers)
                refresh();
            RepeatNavigation((float)delta);
        }
    }

    private void RepeatNavigation(float dt)
    {
        if (!InputDevices.Instance.ActiveFamily.IsGamepad())
        {
            _heldDirection = null; // keyboard already repeats on its own
            return;
        }
        string? held = null;
        foreach (var dir in new[] { "ui_up", "ui_down", "ui_left", "ui_right" })
            if (Godot.Input.IsActionPressed(dir))
                held = dir;
        if (held != _heldDirection)
        {
            _heldDirection = held;
            _heldTime = 0;
            _nextRepeat = RepeatDelay;
            return;
        }
        if (held == null)
            return;
        _heldTime += dt;
        if (_heldTime < _nextRepeat)
            return;
        _nextRepeat += RepeatInterval;

        var focus = GetViewport().GuiGetFocusOwner();
        if (focus == null)
            return;
        if (focus is HSlider slider && held is "ui_left" or "ui_right")
        {
            slider.Value += held == "ui_right" ? slider.Step : -slider.Step;
            return;
        }
        var side = held switch
        {
            "ui_up" => Side.Top,
            "ui_down" => Side.Bottom,
            "ui_left" => Side.Left,
            _ => Side.Right,
        };
        focus.FindValidFocusNeighbor(side)?.GrabFocus();
    }

    public void Toggle()
    {
        if (IsOpen) Close(); else Open();
    }

    public void Open()
    {
        _pausedBeforeOpen = GetTree().Paused;
        _mouseBeforeOpen = Godot.Input.MouseMode;
        if (PauseWhileOpen)
            GetTree().Paused = true;
        Godot.Input.MouseMode = Godot.Input.MouseModeEnum.Visible;
        _panel.Visible = true;
        // Keyboard users land in the console, controller users on the first menu item.
        if (InputDevices.Instance.ActiveFamily == DeviceFamily.KeyboardMouse)
            _console.GrabFocus();
        else
            FocusFirstItem();
    }

    /// <summary>Physics frame the menu last closed on: the button that closed it (Circle = also
    /// Crouch on a controller) must not reach the game.</summary>
    public ulong ClosedAtPhysicsFrame { get; private set; }

    public void Close()
    {
        ClosedAtPhysicsFrame = Engine.GetPhysicsFrames();
        _panel.Visible = false;
        GetTree().Paused = _pausedBeforeOpen;
        Godot.Input.MouseMode = _mouseBeforeOpen;
        GetViewport().GuiReleaseFocus();
    }

    /// <summary>Print a line to the console log.</summary>
    public void Log(string text)
    {
        _log.AppendText(text + "\n");
        GD.Print($"[Debug] {text}");
    }

    private void BuildUi()
    {
        _stats = new Label
        {
            Visible = false,
            HorizontalAlignment = HorizontalAlignment.Right,
            Position = new Vector2(-260, 12),
            Size = new Vector2(240, 80),
            AnchorLeft = 1, AnchorRight = 1,
        };
        _stats.AddThemeColorOverride("font_outline_color", Colors.Black);
        _stats.AddThemeConstantOverride("outline_size", 6);
        AddChild(_stats);

        _panel = new PanelContainer
        {
            AnchorTop = 0, AnchorBottom = 1,
            OffsetLeft = 16, OffsetTop = 16, OffsetBottom = -16, OffsetRight = 16 + 560,
        };
        var style = new StyleBoxFlat { BgColor = new Color(0.05f, 0.06f, 0.08f, 1f), BorderColor = new Color(1, 0.75f, 0.25f) };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(8);
        style.SetContentMarginAll(16);
        _panel.AddThemeStyleboxOverride("panel", style);
        AddChild(_panel);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 8);
        _panel.AddChild(root);

        var header = new HBoxContainer();
        var title = new Label { Text = "DEBUG", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        title.AddThemeFontSizeOverride("font_size", 26);
        title.AddThemeColorOverride("font_color", new Color(1, 0.75f, 0.25f));
        header.AddChild(title);
        header.AddChild(new PromptGlyph { Action = GameActions.DebugMenu, GlyphHeight = 26 });
        header.AddChild(new Label { Text = " close" });
        root.AddChild(header);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true,
        };
        root.AddChild(scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(_list);

        _log = new RichTextLabel
        {
            CustomMinimumSize = new Vector2(0, 140),
            ScrollFollowing = true,
            SelectionEnabled = true,
            FocusMode = Control.FocusModeEnum.None,
        };
        _log.AddThemeFontSizeOverride("normal_font_size", 13);
        root.AddChild(_log);

        _console = new LineEdit { PlaceholderText = "console — type 'help'" };
        _console.TextSubmitted += OnConsoleSubmitted;
        root.AddChild(_console);
    }

    private void QueueRebuild()
    {
        if (_rebuildQueued)
            return;
        _rebuildQueued = true;
        Callable.From(Rebuild).CallDeferred();
    }

    private void Rebuild()
    {
        _rebuildQueued = false;
        var focusedId = GetViewport()?.GuiGetFocusOwner()?.GetMeta("cmd", "").AsString();
        foreach (var child in _list.GetChildren())
            child.QueueFree();
        _refreshers.Clear();

        var commands = DebugCommands.Registry.Commands;
        foreach (var category in commands.Select(c => c.Category).Distinct().OrderBy(CategoryOrder).ThenBy(c => c))
        {
            var header = new Label { Text = category.ToUpperInvariant(), Modulate = new Color(1, 0.75f, 0.25f, 0.85f) };
            header.AddThemeFontSizeOverride("font_size", 13);
            _list.AddChild(header);
            foreach (var command in commands.Where(c => c.Category == category))
                _list.AddChild(BuildRow(command));
        }

        if (!string.IsNullOrEmpty(focusedId) && IsOpen)
            Callable.From(() => FocusCommand(focusedId)).CallDeferred();
    }

    private static int CategoryOrder(string category) => category switch
    {
        "Game" => 0,
        "Scenes" => 1,
        _ => 10,
    };

    private Control BuildRow(DebugCommand command)
    {
        Control focusable;
        Control row;
        switch (command.Kind)
        {
            case DebugCommandKind.Toggle:
                var check = new CheckButton { Text = command.Label, ButtonPressed = command.GetBool!() };
                check.Toggled += on => { command.SetBool!(on); Log($"{command.Id} = {command.ValueText}"); };
                _refreshers.Add(() => check.SetPressedNoSignal(command.GetBool!()));
                row = focusable = check;
                break;
            case DebugCommandKind.Slider:
                var box = new HBoxContainer();
                box.AddChild(new Label { Text = command.Label, CustomMinimumSize = new Vector2(200, 0) });
                var slider = new HSlider
                {
                    MinValue = command.Min, MaxValue = command.Max, Step = command.Step,
                    Value = command.GetFloat!(),
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                };
                var value = new Label { Text = command.ValueText, CustomMinimumSize = new Vector2(56, 0), HorizontalAlignment = HorizontalAlignment.Right };
                slider.ValueChanged += v => { command.SetFloat!((float)v); value.Text = command.ValueText; };
                _refreshers.Add(() =>
                {
                    if (!slider.HasFocus())
                        slider.SetValueNoSignal(command.GetFloat!());
                    value.Text = command.ValueText;
                });
                box.AddChild(slider);
                box.AddChild(value);
                row = box;
                focusable = slider;
                break;
            default:
                var button = new Button { Text = command.Label, Alignment = HorizontalAlignment.Left };
                button.Pressed += () => { command.Run!(); Log($"{command.Id}: done"); };
                row = focusable = button;
                break;
        }
        focusable.SetMeta("cmd", command.Id);
        focusable.FocusMode = Control.FocusModeEnum.All;
        if (command.Help.Length > 0)
            row.TooltipText = $"{command.Id}\n{command.Help}";
        return row;
    }

    private IEnumerable<Control> Focusables() =>
        _list.FindChildren("*", "", true, false).OfType<Control>()
            .Where(c => c.HasMeta("cmd") && !c.IsQueuedForDeletion());

    private void FocusFirstItem() => Focusables().FirstOrDefault()?.GrabFocus();

    private void FocusCommand(string id) =>
        (Focusables().FirstOrDefault(c => c.GetMeta("cmd").AsString() == id) ?? Focusables().FirstOrDefault())?.GrabFocus();

    private void OnConsoleSubmitted(string text)
    {
        _console.Clear();
        if (string.IsNullOrWhiteSpace(text))
            return;
        _history.Add(text);
        _historyIndex = _history.Count;
        _log.AppendText($"> {text}\n");
        var result = DebugCommands.Registry.Execute(text);
        if (result.Length > 0)
            _log.AppendText(result + "\n");
    }

    private void RecallHistory(int direction)
    {
        if (_history.Count == 0)
            return;
        _historyIndex = Math.Clamp(_historyIndex + direction, 0, _history.Count);
        _console.Text = _historyIndex < _history.Count ? _history[_historyIndex] : "";
        _console.CaretColumn = _console.Text.Length;
    }

    private void RegisterBuiltInCommands()
    {
        var r = DebugCommands.Registry;
        _ownCommands.Add(r.Register(DebugCommand.Slider("Game", "Time scale",
            () => (float)Engine.TimeScale, v => Engine.TimeScale = v, 0.05f, 3f, 0.05f, "Slow motion / fast forward")));
        _ownCommands.Add(r.Register(DebugCommand.Toggle("Game", "Pause while menu open",
            () => PauseWhileOpen, v => { PauseWhileOpen = v; GetTree().Paused = v || _pausedBeforeOpen; })));
        _ownCommands.Add(r.Register(DebugCommand.Toggle("Game", "Stats overlay",
            () => _stats.Visible, v => _stats.Visible = v, "FPS, active device, time scale")));
        _ownCommands.Add(r.Register(DebugCommand.Action("Game", "Reload scene",
            () => { Close(); GetTree().ReloadCurrentScene(); })));
        _ownCommands.Add(r.Register(DebugCommand.Action("Game", "Quit", () => GetTree().Quit())));

        foreach (var (label, path) in new[]
                 {
                     ("Main", "res://scenes/Main.tscn"),
                     ("Input test", "res://scenes/debug/InputTest.tscn"),
                     ("Movement test", "res://scenes/debug/MovementTest.tscn"),
                 })
        {
            _ownCommands.Add(r.Register(DebugCommand.Action("Scenes", label,
                () => { Close(); GetTree().ChangeSceneToFile(path); }, $"Load {path}")));
        }
    }
}
