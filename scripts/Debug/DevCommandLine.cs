using Godot;

namespace Muse.Debug;

/// <summary>
/// Autoload. Developer command-line options, passed after "--":
///   --screenshot=&lt;path.png&gt;   save a screenshot after a few frames, then quit
///   --screenshot-frames=&lt;n&gt;    frames to wait first (default 30)
/// Used by CI and for visual checks without a person at the screen.
/// </summary>
public partial class DevCommandLine : Node
{
    private string? _screenshotPath;
    private int _framesLeft = 30;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--screenshot="))
                _screenshotPath = arg["--screenshot=".Length..];
            else if (arg.StartsWith("--screenshot-frames=") && int.TryParse(arg["--screenshot-frames=".Length..], out var n))
                _framesLeft = n;
        }
        SetProcess(_screenshotPath != null);
    }

    public override void _Process(double delta)
    {
        if (--_framesLeft > 0)
            return;
        var image = GetViewport().GetTexture().GetImage();
        image.Convert(Image.Format.Rgb8); // drop alpha so the PNG matches what is on screen
        var err = image.SavePng(_screenshotPath!);
        GD.Print(err == Error.Ok ? $"[Dev] Screenshot saved: {_screenshotPath}" : $"[Dev] Screenshot failed: {err}");
        GetTree().Quit();
    }
}
