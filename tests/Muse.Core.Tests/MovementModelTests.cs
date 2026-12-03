using System.Numerics;
using Muse.Core.Movement;
using Xunit;

namespace Muse.Core.Tests;

public class MovementModelTests
{
    private const float Dt = 1f / 60f;

    private static MoveInput Forward(float tilt = 1f) =>
        new() { Direction = new Vector2(0, tilt), CanStand = true };

    private static void Run(MovementModel m, MoveInput input, float seconds)
    {
        for (var t = 0f; t < seconds; t += Dt)
        {
            m.Step(input, Dt);
            input.CrouchPressed = false;
            input.SprintPressed = false;
        }
    }

    [Fact]
    public void FullTiltReachesRunSpeed()
    {
        var m = new MovementModel(new MovementSettings());
        Run(m, Forward(), 1f);
        Assert.Equal(m.Settings.RunSpeed, m.Speed, 2);
    }

    [Fact]
    public void SpeedRisesSmoothlyWithTilt()
    {
        var previous = 0f;
        for (var tilt = 0.1f; tilt <= 1.001f; tilt += 0.05f)
        {
            var m = new MovementModel(new MovementSettings());
            Run(m, Forward(tilt), 1.5f);
            Assert.True(m.Speed > previous, $"speed not increasing at tilt {tilt}");
            // No big jumps between neighbouring tilts.
            Assert.True(m.Speed - previous < 0.45f, $"jump of {m.Speed - previous:0.00} m/s at tilt {tilt}");
            previous = m.Speed;
        }
    }

    [Theory]
    [InlineData(0f, false, "Standing")]
    [InlineData(0.5f, false, "Walking")]
    [InlineData(1f, false, "Walking")]
    [InlineData(1f, true, "Sprinting")]
    public void StateLabels(float tilt, bool sprint, string expected)
    {
        var m = new MovementModel(new MovementSettings());
        var input = Forward(tilt);
        input.SprintHeld = sprint;
        Run(m, input, 1.5f);
        Assert.Equal(expected, m.StateLabel);
    }

    [Fact]
    public void ReleasingStickStops()
    {
        var m = new MovementModel(new MovementSettings());
        Run(m, Forward(), 1f);
        Run(m, new MoveInput { CanStand = true }, 1f);
        Assert.Equal(0f, m.Speed, 3);
    }

    [Fact]
    public void HoldSprint()
    {
        var m = new MovementModel(new MovementSettings());
        var input = Forward();
        input.SprintHeld = true;
        Run(m, input, 1.5f);
        Assert.True(m.IsSprinting);
        Assert.Equal(m.Settings.SprintSpeed, m.Speed, 2);
    }

    [Fact]
    public void ToggleSprintLatchesUntilStopping()
    {
        var m = new MovementModel(new MovementSettings()) { SprintMode = SprintMode.Toggle };
        var input = Forward();
        input.SprintPressed = true;
        Run(m, input, 1.5f);
        Assert.True(m.IsSprinting);
        Run(m, new MoveInput { CanStand = true }, 0.5f);
        Run(m, Forward(), 0.5f);
        Assert.False(m.IsSprinting);
    }

    [Fact]
    public void AimingCancelsSprintAndSlowsDown()
    {
        var m = new MovementModel(new MovementSettings());
        var input = Forward();
        input.SprintHeld = true;
        input.Aiming = true;
        Run(m, input, 1.5f);
        Assert.False(m.IsSprinting);
        Assert.True(m.Speed < m.Settings.RunSpeed);
    }

    [Theory]
    [InlineData(1f, 0f, 1.2f)]    // strafe right
    [InlineData(-1f, 0f, 1.2f)]   // strafe left
    [InlineData(0f, -1f, 1.1f)]   // backpedal (facing +Y, moving -Y)
    public void AimingLimitsSidewaysAndBackwardSpeed(float x, float y, float expected)
    {
        var m = new MovementModel(new MovementSettings());
        var input = new MoveInput { Direction = new Vector2(x, y), Aiming = true, Facing = new Vector2(0, 1), CanStand = true };
        Run(m, input, 1.5f);
        Assert.Equal(expected, m.Speed, 2);
    }

    [Fact]
    public void AimingForwardIsNotLimitedBySideCap()
    {
        var m = new MovementModel(new MovementSettings());
        var input = new MoveInput { Direction = new Vector2(0, 1), Aiming = true, Facing = new Vector2(0, 1), CanStand = true };
        Run(m, input, 1.5f);
        Assert.Equal(m.Settings.RunSpeed * m.Settings.AimSpeedMultiplier, m.Speed, 2);
    }

    [Fact]
    public void AimingDiagonalIsBetweenForwardAndSide()
    {
        var m = new MovementModel(new MovementSettings());
        var d = Vector2.Normalize(new Vector2(1, 1));
        var input = new MoveInput { Direction = d, Aiming = true, Facing = new Vector2(0, 1), CanStand = true };
        Run(m, input, 1.5f);
        Assert.InRange(m.Speed, 1.2f, m.Settings.RunSpeed * m.Settings.AimSpeedMultiplier);
    }

    [Fact]
    public void CrouchWhileSprintingSlidesThenCrouches()
    {
        var m = new MovementModel(new MovementSettings());
        var input = Forward();
        input.SprintHeld = true;
        Run(m, input, 1.5f);
        input.CrouchPressed = true;
        m.Step(input, Dt);
        Assert.Equal(Stance.Sliding, m.Stance);
        Assert.True(m.Speed >= m.Settings.SlideStartSpeed - 0.5f);
        Run(m, Forward(), 2f);
        Assert.Equal(Stance.Crouching, m.Stance);
    }

    [Fact]
    public void CrouchWhileRunningDoesNotSlide()
    {
        var m = new MovementModel(new MovementSettings());
        Run(m, Forward(), 1f);
        var input = Forward();
        input.CrouchPressed = true;
        m.Step(input, Dt);
        Assert.Equal(Stance.Crouching, m.Stance);
    }

    /// <summary>Quick press and release of crouch (a tap).</summary>
    private static void Tap(MovementModel m, bool canStand = true, bool canProne = true)
    {
        m.Step(new MoveInput { CrouchPressed = true, CrouchHeld = true, CanStand = canStand, CanCrouch = true, CanProne = canProne }, Dt);
        m.Step(new MoveInput { CrouchHeld = true, CanStand = canStand, CanCrouch = true, CanProne = canProne }, Dt);
        m.Step(new MoveInput { CanStand = canStand, CanCrouch = true, CanProne = canProne }, Dt);
    }

    /// <summary>Press and keep holding crouch for the given time, then release.</summary>
    private static void Hold(MovementModel m, float seconds, bool canStand = true, bool canProne = true)
    {
        m.Step(new MoveInput { CrouchPressed = true, CrouchHeld = true, CanStand = canStand, CanCrouch = true, CanProne = canProne }, Dt);
        for (var t = Dt; t < seconds; t += Dt)
            m.Step(new MoveInput { CrouchHeld = true, CanStand = canStand, CanCrouch = true, CanProne = canProne }, Dt);
        m.Step(new MoveInput { CanStand = canStand, CanCrouch = true, CanProne = canProne }, Dt);
    }

    private static void Wait(MovementModel m, float seconds, bool canStand = true)
    {
        for (var t = 0f; t < seconds; t += Dt)
            m.Step(new MoveInput { CanStand = canStand, CanCrouch = true, CanProne = true }, Dt);
    }

    [Fact]
    public void CannotStandUnderLowCeiling()
    {
        var m = new MovementModel(new MovementSettings());
        Tap(m);
        Assert.Equal(Stance.Crouching, m.Stance);
        Tap(m, canStand: false);
        Assert.Equal(Stance.Crouching, m.Stance);
        Tap(m);
        Assert.Equal(Stance.Standing, m.Stance);
    }

    [Fact]
    public void TapCrouchesAtOnce_HoldGoesProne()
    {
        var m = new MovementModel(new MovementSettings());
        m.Step(new MoveInput { CrouchPressed = true, CrouchHeld = true, CanStand = true, CanProne = true }, Dt);
        Assert.Equal(Stance.Crouching, m.Stance); // no delay for the crouch
        m = new MovementModel(new MovementSettings());
        Hold(m, 0.5f);
        Assert.Equal(Stance.GoingProne, m.Stance);
        Wait(m, m.Settings.GoingProneSeconds + 0.05f);
        Assert.Equal(Stance.Prone, m.Stance);
    }

    [Fact]
    public void HoldFromCrouchGoesProne_TapStands()
    {
        var m = new MovementModel(new MovementSettings());
        Tap(m);
        Hold(m, 0.5f);
        Assert.Equal(Stance.GoingProne, m.Stance);

        var n = new MovementModel(new MovementSettings());
        Tap(n);
        Tap(n);
        Assert.Equal(Stance.Standing, n.Stance);
    }

    [Fact]
    public void NoRoomToLieDownStaysCrouched()
    {
        var m = new MovementModel(new MovementSettings());
        Hold(m, 0.6f, canProne: false);
        Assert.Equal(Stance.Crouching, m.Stance);
    }

    [Fact]
    public void ProneHoldGetsUpToStanding_TapToCrouch()
    {
        var m = new MovementModel(new MovementSettings());
        m.ForceStance(Stance.Prone);
        Hold(m, 0.5f);
        Assert.Equal(Stance.GettingUp, m.Stance);
        Assert.Equal(Stance.Standing, m.GetUpTarget);
        Wait(m, m.Settings.GetUpSeconds + 0.05f);
        Assert.Equal(Stance.Standing, m.Stance);

        m.ForceStance(Stance.Prone);
        Tap(m);
        Assert.Equal(Stance.GettingUp, m.Stance);
        Assert.Equal(Stance.Crouching, m.GetUpTarget);
        Wait(m, m.Settings.GetUpToCrouchSeconds + 0.05f);
        Assert.Equal(Stance.Crouching, m.Stance);
    }

    [Fact]
    public void ProneUnderLowCeilingGetsUpToCrouch()
    {
        var m = new MovementModel(new MovementSettings());
        m.ForceStance(Stance.Prone);
        Hold(m, 0.5f, canStand: false);
        Assert.Equal(Stance.Crouching, m.GetUpTarget);
    }

    [Fact]
    public void HoldingAfterGoingProneDoesNotGetStraightUp()
    {
        var m = new MovementModel(new MovementSettings());
        Hold(m, 3f); // keep holding well past going prone
        Wait(m, 1.5f);
        Assert.Equal(Stance.Prone, m.Stance);
    }

    [Fact]
    public void ProneCrawlsSlowly_NoSprint_NoCrawlWhileAiming()
    {
        var m = new MovementModel(new MovementSettings());
        m.ForceStance(Stance.Prone);
        var input = Forward();
        input.SprintHeld = true;
        input.CanCrouch = true;
        Run(m, input, 1.5f);
        Assert.False(m.IsSprinting);
        Assert.Equal(m.Settings.ProneSpeed, m.Speed, 2);
        input.Aiming = true;
        input.Facing = new Vector2(0, 1);
        Run(m, input, 1f);
        Assert.Equal(0f, m.Speed, 2);
        Assert.True(float.IsFinite(m.Velocity.X) && float.IsFinite(m.Velocity.Y)); // was NaN (0 / 0 in the aim limit)
    }

    [Fact]
    public void NoMovementWhileGoingProne()
    {
        var m = new MovementModel(new MovementSettings());
        var input = Forward();
        Run(m, input, 1f);
        m.ForceStance(Stance.GoingProne);
        Run(m, input, 0.5f);
        Assert.Equal(0f, m.Speed, 2);
    }

    [Fact]
    public void SprintingFromCrouchStandsUp()
    {
        var m = new MovementModel(new MovementSettings());
        m.Step(new MoveInput { CrouchPressed = true, CanStand = true }, Dt);
        var input = Forward();
        input.SprintHeld = true;
        Run(m, input, 1f);
        Assert.Equal(Stance.Standing, m.Stance);
        Assert.True(m.IsSprinting);
    }

    [Fact]
    public void SlideSteeringIsLimited()
    {
        var m = new MovementModel(new MovementSettings());
        var input = Forward();
        input.SprintHeld = true;
        Run(m, input, 1.5f);
        input.CrouchPressed = true;
        m.Step(input, Dt);
        // Hard right during the slide: should bend, not snap.
        var right = new MoveInput { Direction = new Vector2(1, 0), CanStand = true };
        Run(m, right, 0.2f);
        var heading = Vector2.Normalize(m.Velocity);
        Assert.True(heading.Y > 0.5f, $"slide snapped to {heading}");
    }
}
