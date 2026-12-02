namespace Muse.Core.Movement;

/// <summary>
/// Tunable on-foot movement values (metres, seconds). Exposed as debug
/// sliders so feel can be tuned live; final values move to data files.
/// </summary>
public sealed class MovementSettings
{
    public float WalkSpeed { get; set; } = 1.7f;   // light stick tilt
    public float RunSpeed { get; set; } = 3.8f;    // full stick / WASD
    public float SprintSpeed { get; set; } = 6.2f;
    public float CrouchSpeed { get; set; } = 1.9f;
    public float AimSpeedMultiplier { get; set; } = 0.6f;

    /// <summary>Stick tilt below which the character walks rather than runs.</summary>
    public float WalkThreshold { get; set; } = 0.55f;

    public float Acceleration { get; set; } = 14f;
    public float Deceleration { get; set; } = 18f;

    public float SlideMinEntrySpeed { get; set; } = 4.8f;
    public float SlideStartSpeed { get; set; } = 7.6f;
    public float SlideFriction { get; set; } = 7f;
    public float SlideSteering { get; set; } = 2.5f; // how much the stick can bend a slide (rad/s)
    public float SlideMaxDuration { get; set; } = 0.9f;
}
