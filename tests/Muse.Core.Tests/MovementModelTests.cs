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
    public void LightTiltWalks()
    {
        var m = new MovementModel(new MovementSettings());
        Run(m, Forward(0.4f), 1f);
        Assert.Equal(m.Settings.WalkSpeed, m.Speed, 2);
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
