using System.Collections.Generic;

namespace Muse.Characters;

/// <summary>One animation clip: where it lives and how it's used.</summary>
/// <param name="NativeSpeed">Ground speed (m/s) the clip was authored at (measured by the asset
/// pipeline); playback is scaled so feet match the actual movement speed. 0 for idles and one-shots.</param>
/// <param name="BlendAt">Gameplay speed (m/s) at which this clip plays on its own in the locomotion
/// blend (e.g. walk at the walking pace, run at full stick tilt). Defaults to NativeSpeed.</param>
public sealed record ClipInfo(string Name, string Path, bool Loop, float NativeSpeed = 0f, float? BlendAt = null)
{
    public float BlendPosition => BlendAt ?? NativeSpeed;
}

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
    public const string WalkBack = "walk_back";
    public const string StrafeLeft = "strafe_left";
    public const string StrafeRight = "strafe_right";
    public const string GoingDown = "going_down";
    public const string Downed = "downed";
    public const string Stabilise = "stabilise";
    public const string GoingProne = "going_prone";
    public const string ProneIdle = "prone_idle";
    public const string ProneCrawl = "prone_crawl";
    public const string ExitingProne = "exiting_prone";
    public const string HitFlinch = "hit_flinch";
    public const string HitLeg = "hit_leg";
    public const string HitStagger = "hit_stagger";

    private const string Dir = "res://assets/animations/soldier/";
    /// <summary>Crawl clip's authored pace (m/s), measured from the hand plants.</summary>
    public const float ProneCrawlNative = 0.6f;

    // Clips are optional: each is used automatically once its file exists.
    public static IReadOnlyList<ClipInfo> All { get; } = new ClipInfo[]
    {
        new(Idle, Dir + "idle.glb", Loop: true),
        // Native speeds measured from planted-foot slide (tools/blender/measure_stride_speed.py);
        // BlendAt = the gameplay speed where each clip plays alone (walk / full tilt / sprint).
        new(Walk, Dir + "walk.glb", Loop: true, NativeSpeed: 1.41f, BlendAt: 1.4f),
        new(Run, Dir + "run.glb", Loop: true, NativeSpeed: 4.77f, BlendAt: 3.8f),
        new(Sprint, Dir + "sprint.glb", Loop: true, NativeSpeed: 4.77f, BlendAt: 6.2f),
        new(CrouchIdle, Dir + "crouch_idle.glb", Loop: true),
        new(CrouchWalk, Dir + "crouch_walk.glb", Loop: true, NativeSpeed: 1.51f),
        new(Slide, Dir + "slide.glb", Loop: false),
        // Wounded: collapse once, then lie downed; kneel and treat a casualty.
        new(GoingDown, Dir + "going_down.glb", Loop: false),
        new(Downed, Dir + "downed.glb", Loop: true),
        new(Stabilise, Dir + "stabilise.glb", Loop: true),
        // Prone: drop down (one-shot, ends in a push-up: blends into the idle), lie, crawl, get up.
        new(GoingProne, Dir + "going_prone.glb", Loop: false),
        new(ProneIdle, Dir + "prone_idle.glb", Loop: true),
        new(ProneCrawl, Dir + "prone_crawl.glb", Loop: true, NativeSpeed: ProneCrawlNative),
        new(ExitingProne, Dir + "exiting_prone.glb", Loop: false),
        // Hit reactions (one-shots blended over the current pose, standing only).
        new(HitFlinch, Dir + "hit_flinch.glb", Loop: false),
        new(HitLeg, Dir + "hit_leg.glb", Loop: false),
        new(HitStagger, Dir + "hit_stagger.glb", Loop: false),
        // Directional set, used while aiming (facing the camera, moving any direction).
        // Retimed so every directional clip has a 1.0 s stride starting on a left-foot plant
        // (tools/blender/retime_animation.py), so they can be blended in step.
        new(WalkBack, Dir + "walk_back.glb", Loop: true, NativeSpeed: 1.11f),
        // Strafes: sideways component only (the clip also swings the feet fore/aft).
        new(StrafeLeft, Dir + "strafe_left.glb", Loop: true, NativeSpeed: 0.48f),
        new(StrafeRight, Dir + "strafe_right.glb", Loop: true, NativeSpeed: 0.48f),
    };
}
