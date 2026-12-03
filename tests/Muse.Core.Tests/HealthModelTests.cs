using Muse.Core.Combat;
using Xunit;

namespace Muse.Core.Tests;

public class HealthModelTests
{
    [Theory]
    [InlineData(HitZone.Head)]
    [InlineData(HitZone.Heart)]
    public void BulletToHeadOrHeartKillsInstantly(HitZone zone)
    {
        var h = new HealthModel();
        h.Apply(new Damage(zone, DamageType.Bullet, 1f));
        Assert.True(h.IsDead);
        Assert.Contains(zone.ToString().ToLowerInvariant(), h.CauseOfDeath);
    }

    [Fact]
    public void LethalExplosionKillsInstantly()
    {
        var h = new HealthModel();
        h.Apply(new Damage(HitZone.Chest, DamageType.Explosion, 80f));
        Assert.True(h.IsDead);
    }

    [Fact]
    public void WeakExplosionIsNormalDamage()
    {
        var h = new HealthModel();
        h.Apply(new Damage(HitZone.Chest, DamageType.Explosion, 30f));
        Assert.True(h.IsAlive);
        Assert.Equal(70f, h.Health, 3);
    }

    [Fact]
    public void BodyShotsBringCharacterDownNotDead()
    {
        var h = new HealthModel();
        for (var i = 0; i < 4; i++) // 4 x 25 = 100: exactly down
            h.Apply(new Damage(HitZone.Chest, DamageType.Bullet, 25f));
        Assert.Equal(VitalState.Downed, h.State);
        Assert.Equal(h.Settings.BleedOutSeconds, h.BleedOutRemaining, 3);
    }

    [Fact]
    public void LimbsTakeLessDamage()
    {
        var h = new HealthModel();
        h.Apply(new Damage(HitZone.LeftLeg, DamageType.Bullet, 20f));
        Assert.True(h.Health > 80f);
    }

    [Fact]
    public void DownedBleedsOutToDeath()
    {
        var h = new HealthModel();
        h.GoDown();
        h.Tick(h.Settings.BleedOutSeconds - 1f);
        Assert.Equal(VitalState.Downed, h.State);
        h.Tick(2f);
        Assert.True(h.IsDead);
        Assert.Equal("bled out", h.CauseOfDeath);
    }

    [Fact]
    public void StabilisingStopsBleeding()
    {
        var h = new HealthModel();
        h.GoDown();
        Assert.False(h.Stabilise(h.Settings.StabiliseSeconds - 0.5f));
        Assert.True(h.Stabilise(1f));
        Assert.Equal(VitalState.Stabilised, h.State);
        h.Tick(1000f);
        Assert.False(h.IsDead);
    }

    [Fact]
    public void InterruptingTreatmentLosesProgress()
    {
        var h = new HealthModel();
        h.GoDown();
        h.Stabilise(3f);
        h.CancelStabilise();
        Assert.False(h.Stabilise(2f));
    }

    [Fact]
    public void HitWhileDownedShortensBleedOutAndUndoesStabilisation()
    {
        var h = new HealthModel();
        h.GoDown();
        h.Stabilise(h.Settings.StabiliseSeconds);
        h.Apply(new Damage(HitZone.Chest, DamageType.Bullet, 10f));
        Assert.Equal(VitalState.Downed, h.State);
        Assert.Equal(h.Settings.BleedOutSeconds - h.Settings.DownedHitPenaltySeconds, h.BleedOutRemaining, 3);
    }

    [Fact]
    public void HeadshotKillsDownedCharacter()
    {
        var h = new HealthModel();
        h.GoDown();
        h.Apply(new Damage(HitZone.Head, DamageType.Bullet, 1f));
        Assert.True(h.IsDead);
    }

    [Fact]
    public void InvulnerableIgnoresEverything()
    {
        var h = new HealthModel { Invulnerable = true };
        h.Apply(new Damage(HitZone.Head, DamageType.Bullet, 100f));
        Assert.True(h.IsAlive);
    }

    [Fact]
    public void StateChangedFires()
    {
        var h = new HealthModel();
        var states = new System.Collections.Generic.List<VitalState>();
        h.StateChanged += states.Add;
        h.GoDown();
        h.Kill("test");
        Assert.Equal(new[] { VitalState.Downed, VitalState.Dead }, states);
    }
}

public class AnatomyTests
{
    private static Damage Shot(HitZone zone, params Organ[] organs) => new(zone, DamageType.Bullet, 20f, organs);

    [Theory]
    [InlineData(Organ.Brain)]
    [InlineData(Organ.UpperSpine)]
    [InlineData(Organ.Heart)]
    public void VitalOrgansKillInstantly(Organ organ)
    {
        var h = new HealthModel();
        h.Apply(Shot(HitZone.Chest, organ));
        Assert.True(h.IsDead);
    }

    [Fact]
    public void HeadShotMissingTheBrainIsNotInstant()
    {
        var h = new HealthModel();
        h.Apply(Shot(HitZone.Head)); // grazed the skull, no organ
        Assert.True(h.IsAlive);
    }

    [Fact]
    public void LungShotBleedsThenGoesDown()
    {
        var h = new HealthModel();
        h.Apply(Shot(HitZone.Chest, Organ.LungLeft));
        Assert.True(h.IsAlive);
        Assert.True(h.BleedPerSecond > 3f);
        for (var i = 0; i < 40; i++) h.Tick(1f);
        Assert.Equal(VitalState.Downed, h.State);
    }

    [Fact]
    public void ArteryBleedsFasterThanFlesh()
    {
        var artery = new HealthModel();
        artery.Apply(Shot(HitZone.LeftLeg, Organ.FemoralLeft));
        var flesh = new HealthModel();
        flesh.Apply(Shot(HitZone.LeftLeg));
        for (var i = 0; i < 10; i++) { artery.Tick(1f); flesh.Tick(1f); }
        Assert.True(artery.Health < flesh.Health - 50f);
    }

    [Fact]
    public void LowerSpineCollapsesWithoutKilling()
    {
        var h = new HealthModel();
        h.Apply(Shot(HitZone.Abdomen, Organ.LowerSpine));
        Assert.Equal(VitalState.Downed, h.State);
        Assert.Equal("spine injury", h.DownCause);
    }

    [Fact]
    public void StabilisingStopsBleeding()
    {
        var h = new HealthModel();
        h.Apply(Shot(HitZone.Chest, Organ.Liver));
        h.GoDown();
        h.Stabilise(h.Settings.StabiliseSeconds);
        Assert.Equal(0f, h.BleedPerSecond);
    }
}
