using System.Numerics;

namespace Muse.Core.Movement;

public enum Stance
{
    Standing,
    Crouching,
    Sliding,
    /// <summary>Dropping to the ground (timed, no movement).</summary>
    GoingProne,
    /// <summary>Lying on the belly: crawls slowly, can't sprint.</summary>
    Prone,
    /// <summary>Getting up from prone to <see cref="MovementModel.GetUpTarget"/> (timed, no movement).</summary>
    GettingUp,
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
    /// <summary>Crouch button is down (tap = crouch / stand, hold = prone / get up).</summary>
    public bool CrouchHeld;
    public bool Aiming;
    /// <summary>False when something is overhead and standing up would clip.</summary>
    public bool CanStand;
    /// <summary>Room to lie down (nothing in the way of the body along the facing).</summary>
    public bool CanProne;
    /// <summary>Room to get up to a crouch from prone.</summary>
    public bool CanCrouch;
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

    /// <summary>Time in the current stance (s).</summary>
    public float StanceTime { get; private set; }
    /// <summary>Stance reached when <see cref="Stance.GettingUp"/> finishes.</summary>
    public Stance GetUpTarget { get; private set; } = Stance.Standing;
    /// <summary>Duration of the current timed transition (going prone / getting up).</summary>
    public float TransitionSeconds => Stance switch
    {
        Stance.GoingProne => Settings.GoingProneSeconds,
        Stance.GettingUp => GetUpTarget == Stance.Crouching ? Settings.GetUpToCrouchSeconds : Settings.GetUpSeconds,
        _ => 0f,
    };
    public bool IsProneOrTransition => Stance is Stance.GoingProne or Stance.Prone or Stance.GettingUp;

    /// <summary>Stumbling after a leg hit: slower, can't sprint.</summary>
    public float StumbleRemaining { get; private set; }
    /// <summary>Speed multiplier while stumbling.</summary>
    public float StumbleSpeedFactor { get; set; } = 0.45f;
    public bool IsStumbling => StumbleRemaining > 0f;

    /// <summary>Start (or extend) a stumble after a leg hit.</summary>
    public void Stumble(float seconds) => StumbleRemaining = Math.Max(StumbleRemaining, seconds);

    private float _crouchHeldTime;
    private bool _holdUsed;        // this press already did its hold action
    private Stance _pressStance;   // stance when the crouch button went down

    public float Speed => Velocity.Length();

    /// <summary>Below this speed (m/s) the character counts as standing still.</summary>
    public const float StillSpeed = 0.15f;

    /// <summary>Human-readable state for debug display.</summary>
    public string StateLabel => Stance switch
    {
        Stance.Sliding => "Sliding",
        Stance.GoingProne => "Going prone",
        Stance.GettingUp => "Getting up",
        Stance.Prone => Speed > StillSpeed ? "Crawling" : "Prone",
        Stance.Crouching => Speed > StillSpeed ? "Crouch walking" : "Crouching",
        _ when IsSprinting => "Sprinting",
        _ when IsStumbling => "Stumbling",
        _ => Speed > StillSpeed ? "Walking" : "Standing",
    };

    /// <summary>Velocity changed externally (e.g. ran into a wall); keep the model in sync.</summary>
    public void SyncVelocity(Vector2 velocity) => Velocity = velocity;

    public void Step(MoveInput input, float dt)
    {
        var magnitude = Math.Clamp(input.Direction.Length(), 0f, 1f);
        var direction = magnitude > 0.001f ? Vector2.Normalize(input.Direction) : Vector2.Zero;

        StanceTime += dt;
        StumbleRemaining = Math.Max(0f, StumbleRemaining - dt);
        UpdateSprint(input, magnitude);
        UpdateStance(input, dt);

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
        IsSprinting = _sprintLatched && !input.Aiming && !IsStumbling && magnitude > 0.2f && Stance is Stance.Standing or Stance.Crouching;
    }

    private void UpdateStance(MoveInput input, float dt)
    {
        // Tap / hold of the crouch button.
        var released = !input.CrouchHeld && _crouchHeldTime > 0f;
        var tapped = released && !_holdUsed && _crouchHeldTime < Settings.ProneHoldSeconds;
        if (input.CrouchPressed)
        {
            _pressStance = Stance;
            _holdUsed = false;
            _crouchHeldTime = 0f;
        }
        var held = input.CrouchHeld || input.CrouchPressed;
        _crouchHeldTime = held ? _crouchHeldTime + dt : 0f;
        var holdReached = held && !_holdUsed && _crouchHeldTime >= Settings.ProneHoldSeconds;
        if (!held)
            _holdUsed = false;

        switch (Stance)
        {
            // Press: crouch at once (or slide out of a sprint); keep holding to go prone.
            case Stance.Standing when input.CrouchPressed:
                if (IsSprinting && Speed >= Settings.SlideMinEntrySpeed)
                    StartSlide();
                else
                    SetStance(Stance.Crouching);
                break;
            case Stance.Crouching when holdReached && input.CanProne:
                _holdUsed = true;
                SetStance(Stance.GoingProne);
                break;
            // Tap while crouched stands up (on release, so a hold can go prone instead).
            case Stance.Crouching when (tapped && _pressStance == Stance.Crouching || IsSprinting) && input.CanStand:
                SetStance(Stance.Standing);
                break;
            case Stance.Crouching:
                IsSprinting = false; // can't sprint until there's room to stand
                break;
            case Stance.GoingProne when StanceTime >= Settings.GoingProneSeconds:
                SetStance(Stance.Prone);
                break;
            // Prone: hold gets up to standing (a crouch if there's no headroom), a tap to a crouch.
            case Stance.Prone when holdReached && (input.CanStand || input.CanCrouch):
                _holdUsed = true;
                StartGetUp(input.CanStand ? Stance.Standing : Stance.Crouching);
                break;
            case Stance.Prone when tapped && _pressStance == Stance.Prone && input.CanCrouch:
                StartGetUp(Stance.Crouching);
                break;
            case Stance.GettingUp when StanceTime >= TransitionSeconds:
                SetStance(GetUpTarget);
                break;
        }
        if (IsProneOrTransition)
        {
            IsSprinting = false;
            _sprintLatched = false;
        }
    }

    private void StartGetUp(Stance target)
    {
        GetUpTarget = target;
        SetStance(Stance.GettingUp);
    }

    private void SetStance(Stance stance)
    {
        Stance = stance;
        StanceTime = 0f;
    }

    /// <summary>Force a stance (debug / scripted), e.g. go prone instantly.</summary>
    public void ForceStance(Stance stance)
    {
        SetStance(stance);
        if (IsProneOrTransition)
            Velocity = Vector2.Zero;
    }

    private void StartSlide()
    {
        SetStance(Stance.Sliding);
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
            SetStance(Stance.Crouching);
    }

    private float TargetSpeed(float magnitude, bool aiming, Vector2 direction, Vector2 facing)
    {
        var speed = TargetSpeed(magnitude, aiming);
        if (speed <= 1e-4f || !aiming || facing.LengthSquared() < 0.5f || direction.LengthSquared() < 1e-6f)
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
        if (Stance is Stance.GoingProne or Stance.GettingUp)
            return 0f;
        if (Stance == Stance.Prone)
            return aiming ? 0f : Settings.ProneSpeed * curve; // aiming prone: turn only, no crawling
        if (Stance == Stance.Crouching)
            speed = Settings.CrouchSpeed * curve;
        else if (IsSprinting)
            speed = Settings.SprintSpeed;
        else
            speed = Settings.RunSpeed * curve;
        if (aiming)
            speed = Math.Min(speed, Settings.RunSpeed) * Settings.AimSpeedMultiplier;
        if (IsStumbling)
            speed *= StumbleSpeedFactor;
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
