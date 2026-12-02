using Godot;

namespace Muse.Debug;

/// <summary>
/// Autoload. Developer command-line options, passed after "--":
///   --screenshot=&lt;path.png&gt;   save a screenshot after a few frames, then quit
///   --screenshot-frames=&lt;n&gt;    frames to wait first (default 30)
///   --hold=&lt;action&gt;[,&lt;action&gt;...]   hold input actions from the start
///   --press-at=&lt;frame&gt;:&lt;action&gt;      tap an action at a frame (repeatable)
///   --release-at=&lt;frame&gt;:&lt;action&gt;    release a held action at a frame (repeatable)
/// Used by CI and for visual checks without a person at the screen.
/// </summary>
public partial class DevCommandLine : Node
{
    private string? _screenshotPath;
    private int _framesLeft = 30;
    private int _frame;
    private readonly System.Collections.Generic.List<(int Frame, string Action, bool Press)> _scripted = new();

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--screenshot="))
                _screenshotPath = arg["--screenshot=".Length..];
            else if (arg.StartsWith("--screenshot-frames=") && int.TryParse(arg["--screenshot-frames=".Length..], out var n))
                _framesLeft = n;
            else if (arg.StartsWith("--hold="))
                foreach (var action in arg["--hold=".Length..].Split(','))
                    _scripted.Add((1, action, true));
            else if (TryFrameAction(arg, "--press-at=", out var f, out var a))
            {
                _scripted.Add((f, a, true));
                _scripted.Add((f + 2, a, false));
            }
            else if (TryFrameAction(arg, "--release-at=", out f, out a))
                _scripted.Add((f, a, false));
        }
        SetProcess(_screenshotPath != null || _scripted.Count > 0);
    }

    private static bool TryFrameAction(string arg, string prefix, out int frame, out string action)
    {
        frame = 0;
        action = "";
        if (!arg.StartsWith(prefix))
            return false;
        var parts = arg[prefix.Length..].Split(':', 2);
        if (parts.Length != 2 || !int.TryParse(parts[0], out frame))
            return false;
        action = parts[1];
        return true;
    }

    public override void _Process(double delta)
    {
        _frame++;
        foreach (var (frame, action, press) in _scripted)
        {
            if (frame != _frame || !InputMap.HasAction(action))
                continue;
            if (press) Input.ActionPress(action); else Input.ActionRelease(action);
        }
        if (_screenshotPath == null || --_framesLeft > 0)
            return;
        var image = GetViewport().GetTexture().GetImage();
        image.Convert(Image.Format.Rgb8); // drop alpha so the PNG matches what is on screen
        var err = image.SavePng(_screenshotPath!);
        GD.Print(err == Error.Ok ? $"[Dev] Screenshot saved: {_screenshotPath}" : $"[Dev] Screenshot failed: {err}");
        GetTree().Quit();
    }
}
