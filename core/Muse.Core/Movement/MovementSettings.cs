namespace Muse.Core.Movement;

/// <summary>
/// Tunable on-foot movement values (metres, seconds). Exposed as debug
/// sliders so feel can be tuned live; final values move to data files.
/// </summary>
public sealed class MovementSettings
{
    public float RunSpeed { get; set; } = 3.8f;    // full stick tilt / WASD
    public float SprintSpeed { get; set; } = 6.2f;
    public float CrouchSpeed { get; set; } = 1.9f;
    public float AimSpeedMultiplier { get; set; } = 0.6f;

    /// <summary>While aiming: top speed moving sideways (side-stepping is slower than walking forward).</summary>
    public float AimSideSpeed { get; set; } = 1.2f;
    /// <summary>While aiming: top speed moving backward.</summary>
    public float AimBackSpeed { get; set; } = 1.1f;

    /// <summary>
    /// Shape of the stick-tilt → speed curve (speed = RunSpeed × tilt^exponent).
    /// 1 = linear; higher = more precision at small tilts. No steps or jumps.
    /// </summary>
    public float AnalogExponent { get; set; } = 1.5f;

    public float Acceleration { get; set; } = 14f;
    public float Deceleration { get; set; } = 18f;

    public float SlideMinEntrySpeed { get; set; } = 4.8f;
    public float SlideStartSpeed { get; set; } = 7.6f;
    public float SlideFriction { get; set; } = 7f;
    public float SlideSteering { get; set; } = 1.25f; // how much the stick can bend a slide (rad/s)
    public float SlideMaxDuration { get; set; } = 0.9f;
}
