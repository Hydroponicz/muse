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

    [Fact]
    public void CannotStandUnderLowCeiling()
    {
        var m = new MovementModel(new MovementSettings());
        m.Step(new MoveInput { CrouchPressed = true, CanStand = true }, Dt);
        Assert.Equal(Stance.Crouching, m.Stance);
        m.Step(new MoveInput { CrouchPressed = true, CanStand = false }, Dt);
        Assert.Equal(Stance.Crouching, m.Stance);
        m.Step(new MoveInput { CrouchPressed = true, CanStand = true }, Dt);
        Assert.Equal(Stance.Standing, m.Stance);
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
