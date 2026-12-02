using System.Collections.Generic;

namespace Muse.Characters;

/// <summary>One animation clip: where it lives and how it's used.</summary>
/// <param name="NativeSpeed">Ground speed (m/s) the clip was authored at; playback is scaled
/// so feet match the actual movement speed. 0 for idles and one-shots.</param>
public sealed record ClipInfo(string Name, string Path, bool Loop, float NativeSpeed = 0f);

/// <summary>Animation set for humanoids on the soldier skeleton (meshy rig, 24 bones).</summary>
public static class SoldierClips
{
    public const string Idle = "idle";
    public const string Walk = "walk";
    public const string Run = "run";
    public const string Sprint = "sprint";
    public const string CrouchIdle = "crouch_idle";
    public const string CrouchWalk = "crouch_walk";
    public const string Slide = "slide";

    private const string Dir = "res://assets/animations/soldier/";

    // Walk and run are listed but optional: they're used automatically once their files exist.
    public static IReadOnlyList<ClipInfo> All { get; } = new ClipInfo[]
    {
        new(Idle, Dir + "idle.glb", Loop: true),
        new(Walk, Dir + "walk.glb", Loop: true, NativeSpeed: 0.97f),
        new(Run, Dir + "run.glb", Loop: true, NativeSpeed: 3.8f),
        new(Sprint, Dir + "sprint.glb", Loop: true, NativeSpeed: 6.2f),
        new(CrouchIdle, Dir + "crouch_idle.glb", Loop: true),
        new(CrouchWalk, Dir + "crouch_walk.glb", Loop: true, NativeSpeed: 1.51f),
        new(Slide, Dir + "slide.glb", Loop: false),
    };
}
