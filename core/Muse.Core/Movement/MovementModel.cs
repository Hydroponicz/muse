using System.Numerics;

namespace Muse.Core.Movement;

public enum Stance
{
    Standing,
    Crouching,
    Sliding,
}

public enum SprintMode
{
    /// <summary>Sprint while the button is held (keyboard default).</summary>
    Hold,
    /// <summary>Click to sprint; stops when the player stops moving or aims (gamepad default, L3).</summary>
    Toggle,
}

/// <summary>One frame of movement input, already rotated into world space (X/Z plane as X/Y).</summary>
public struct MoveInput
{
    /// <summary>Desired direction, magnitude 0..1 (stick tilt).</summary>
    public Vector2 Direction;
    public bool SprintHeld;
    public bool SprintPressed;
    public bool CrouchPressed;
    public bool Aiming;
    /// <summary>False when something is overhead and standing up would clip.</summary>
    public bool CanStand;
    /// <summary>Direction the character faces (unit, world X/Z as X/Y). Used while aiming to limit
    /// sideways and backward speed. Zero = no limit.</summary>
    public Vector2 Facing;
}

/// <summary>
/// Engine-independent horizontal movement: stance changes, sprinting,
/// sliding and acceleration. The engine applies gravity and collisions.
/// </summary>
public sealed class MovementModel
{
    public MovementModel(MovementSettings settings) => Settings = settings;

    public MovementSettings Settings { get; }
    public SprintMode SprintMode { get; set; } = SprintMode.Hold;

    public Stance Stance { get; private set; } = Stance.Standing;
    public Vector2 Velocity { get; private set; }
    public bool IsSprinting { get; private set; }
    public float SlideTime { get; private set; }

    private bool _sprintLatched;

    public float Speed => Velocity.Length();

    /// <summary>Below this speed (m/s) the character counts as standing still.</summary>
    public const float StillSpeed = 0.15f;

    /// <summary>Human-readable state for debug display.</summary>
    public string StateLabel => Stance switch
    {
        Stance.Sliding => "Sliding",
        Stance.Crouching => Speed > StillSpeed ? "Crouch walking" : "Crouching",
        _ when IsSprinting => "Sprinting",
        _ => Speed > StillSpeed ? "Walking" : "Standing",
    };

    /// <summary>Velocity changed externally (e.g. ran into a wall); keep the model in sync.</summary>
    public void SyncVelocity(Vector2 velocity) => Velocity = velocity;

    public void Step(MoveInput input, float dt)
    {
        var magnitude = Math.Clamp(input.Direction.Length(), 0f, 1f);
        var direction = magnitude > 0.001f ? Vector2.Normalize(input.Direction) : Vector2.Zero;

        UpdateSprint(input, magnitude);
        UpdateStance(input);

        if (Stance == Stance.Sliding)
        {
            StepSlide(direction, magnitude, dt);
            return;
        }

        var target = direction * TargetSpeed(magnitude, input.Aiming, direction, input.Facing);
        if (magnitude <= 0.001f)
            target = Vector2.Zero;
        var rate = target.LengthSquared() > Velocity.LengthSquared() ? Settings.Acceleration : Settings.Deceleration;
        Velocity = MoveTowards(Velocity, target, rate * dt);
    }

    private void UpdateSprint(MoveInput input, float magnitude)
    {
        if (SprintMode == SprintMode.Toggle)
        {
            if (input.SprintPressed && magnitude > 0.2f)
                _sprintLatched = true;
            if (magnitude < 0.2f || input.Aiming)
                _sprintLatched = false;
        }
        else
        {
            _sprintLatched = input.SprintHeld;
        }
        IsSprinting = _sprintLatched && !input.Aiming && magnitude > 0.2f && Stance != Stance.Sliding;
    }

    private void UpdateStance(MoveInput input)
    {
        switch (Stance)
        {
            case Stance.Standing when input.CrouchPressed:
                if (IsSprinting && Speed >= Settings.SlideMinEntrySpeed)
                    StartSlide();
                else
                    Stance = Stance.Crouching;
                break;
            case Stance.Crouching when (input.CrouchPressed || IsSprinting) && input.CanStand:
                Stance = Stance.Standing;
                break;
            case Stance.Crouching:
                IsSprinting = false; // can't sprint until there's room to stand
                break;
        }
    }

    private void StartSlide()
    {
        Stance = Stance.Sliding;
        SlideTime = 0f;
        IsSprinting = false;
        _sprintLatched = false;
        var dir = Speed > 0.001f ? Vector2.Normalize(Velocity) : Vector2.UnitY;
        Velocity = dir * Math.Max(Speed, Settings.SlideStartSpeed);
    }

    private void StepSlide(Vector2 direction, float magnitude, float dt)
    {
        SlideTime += dt;
        var speed = Math.Max(0f, Speed - Settings.SlideFriction * dt);
        var heading = Speed > 0.001f ? Vector2.Normalize(Velocity) : Vector2.UnitY;

        // Limited steering toward the stick direction.
        if (magnitude > 0.2f)
        {
            var angle = SignedAngle(heading, direction);
            var maxTurn = Settings.SlideSteering * dt * magnitude;
            heading = Rotate(heading, Math.Clamp(angle, -maxTurn, maxTurn));
        }
        Velocity = heading * speed;

        if (SlideTime >= Settings.SlideMaxDuration || speed <= Settings.CrouchSpeed)
            Stance = Stance.Crouching;
    }

    private float TargetSpeed(float magnitude, bool aiming, Vector2 direction, Vector2 facing)
    {
        var speed = TargetSpeed(magnitude, aiming);
        if (!aiming || facing.LengthSquared() < 0.5f || direction.LengthSquared() < 1e-6f)
            return speed;
        // Elliptical limit around the facing direction: full speed ahead, slower sideways/backward.
        var forward = Vector2.Dot(direction, facing);
        var side = MathF.Abs(direction.X * facing.Y - direction.Y * facing.X);
        var along = forward >= 0 ? speed : Math.Min(speed, Settings.AimBackSpeed);
        var across = Math.Min(speed, Settings.AimSideSpeed);
        var limit = 1f / MathF.Sqrt(forward * forward / (along * along) + side * side / (across * across));
        return Math.Min(speed, limit);
    }

    private float TargetSpeed(float magnitude, bool aiming)
    {
        // Smooth curve from tilt to speed: precise at small tilts, no sudden steps.
        var curve = MathF.Pow(magnitude, Settings.AnalogExponent);
        float speed;
        if (Stance == Stance.Crouching)
            speed = Settings.CrouchSpeed * curve;
        else if (IsSprinting)
            speed = Settings.SprintSpeed;
        else
            speed = Settings.RunSpeed * curve;
        if (aiming)
            speed = Math.Min(speed, Settings.RunSpeed) * Settings.AimSpeedMultiplier;
        return speed;
    }

    private static Vector2 MoveTowards(Vector2 from, Vector2 to, float maxDelta)
    {
        var delta = to - from;
        var length = delta.Length();
        return length <= maxDelta || length < 1e-6f ? to : from + delta / length * maxDelta;
    }

    private static float SignedAngle(Vector2 a, Vector2 b) =>
        MathF.Atan2(a.X * b.Y - a.Y * b.X, Vector2.Dot(a, b));

    private static Vector2 Rotate(Vector2 v, float radians)
    {
        var (sin, cos) = MathF.SinCos(radians);
        return new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
    }
}
