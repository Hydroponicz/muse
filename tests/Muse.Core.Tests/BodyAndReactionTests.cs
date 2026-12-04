using System.Numerics;
using Muse.Core.Combat;
using Muse.Core.Movement;
using Xunit;

namespace Muse.Core.Tests;

public class BodyAndReactionTests
{
    private sealed class Body { }

    [Fact]
    public void OldestBodyRemovedWhenOverTheLimit()
    {
        var t = new BodyTracker<Body>(new BodySettings { MaxBodies = 2, LifetimeSeconds = 0 });
        var a = new Body(); var b = new Body(); var c = new Body();
        Assert.Empty(t.Add(a, 0));
        Assert.Empty(t.Add(b, 1));
        Assert.Equal(new[] { a }, t.Add(c, 2));
        Assert.Equal(2, t.Count);
    }

    [Fact]
    public void BodiesExpireAfterTheLifetime_ZeroMeansStay()
    {
        var t = new BodyTracker<Body>(new BodySettings { MaxBodies = 10, LifetimeSeconds = 60 });
        var a = new Body(); var b = new Body();
        t.Add(a, 0); t.Add(b, 30);
        Assert.Empty(t.Update(59));
        Assert.Equal(new[] { a }, t.Update(60));
        Assert.Equal(new[] { b }, t.Update(95));

        var forever = new BodyTracker<Body>(new BodySettings { MaxBodies = 10, LifetimeSeconds = 0 });
        forever.Add(a, 0);
        Assert.Empty(forever.Update(1e6f));
    }

    [Fact]
    public void LoweringTheLimitTrimsOnUpdate_AndRemoveForgets()
    {
        var s = new BodySettings { MaxBodies = 5, LifetimeSeconds = 0 };
        var t = new BodyTracker<Body>(s);
        var bodies = Enumerable.Range(0, 5).Select(_ => new Body()).ToList();
        for (var i = 0; i < 5; i++) t.Add(bodies[i], i);
        Assert.True(t.Remove(bodies[4]));
        s.MaxBodies = 2;
        Assert.Equal(new[] { bodies[0], bodies[1] }, t.Update(10));
        Assert.Equal(2, t.Count);
    }

    [Fact]
    public void HitReactionsByZone()
    {
        Assert.Equal(ReactionPart.Head, HitReactionRules.For(HitZone.Head, DamageType.Bullet, 40).Part);
        Assert.Equal(ReactionPart.Torso, HitReactionRules.For(HitZone.Heart, DamageType.Bullet, 40).Part);
        var leg = HitReactionRules.For(HitZone.LeftLeg, DamageType.Bullet, 40);
        Assert.Equal(ReactionPart.LeftLeg, leg.Part);
        Assert.True(leg.StumbleSeconds > 0);
        Assert.Equal(0f, HitReactionRules.For(HitZone.Chest, DamageType.Bullet, 40).StumbleSeconds);
        // Weak hits still react a little; big hits cap at full strength.
        Assert.Equal(0.25f, HitReactionRules.For(HitZone.Chest, DamageType.Bullet, 1).Strength);
        Assert.Equal(1f, HitReactionRules.For(HitZone.Chest, DamageType.Bullet, 500).Strength);
        Assert.Equal(ReactionPart.Torso, HitReactionRules.For(HitZone.LeftArm, DamageType.Explosion, 30).Part);
    }

    [Fact]
    public void StumbleSlowsAndStopsSprintingForAWhile()
    {
        var m = new MovementModel(new MovementSettings());
        var input = new MoveInput { Direction = new Vector2(0, 1), CanStand = true, SprintHeld = true };
        for (var i = 0; i < 60; i++) m.Step(input, 1f / 60f);
        Assert.True(m.IsSprinting);
        m.Stumble(0.7f);
        for (var i = 0; i < 30; i++) m.Step(input, 1f / 60f);
        Assert.False(m.IsSprinting);
        Assert.True(m.Speed < m.Settings.RunSpeed * 0.6f, $"speed {m.Speed}");
        for (var i = 0; i < 90; i++) m.Step(input, 1f / 60f);
        Assert.True(m.IsSprinting);
    }
}
