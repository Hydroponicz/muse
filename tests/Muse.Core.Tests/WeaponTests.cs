using Muse.Core.Combat;
using Xunit;

namespace Muse.Core.Tests;

public class WeaponTests
{
    private static WeaponState Rifle() => new(WeaponCatalog.Carbine());
    private static WeaponState Pistol() => new(WeaponCatalog.Pistol());

    [Fact]
    public void SemiAutoFiresOncePerPull()
    {
        var w = Pistol();
        Assert.Equal(FireResult.Fired, w.Trigger(true));
        for (var i = 0; i < 30; i++) { w.Update(0.016f); Assert.Equal(FireResult.None, w.Trigger(true)); }
        w.Trigger(false);
        Assert.Equal(FireResult.Fired, w.Trigger(true));
        Assert.Equal(15, w.Magazine);
    }

    [Fact]
    public void FullAutoFiresAtRateOfFireWhileHeld()
    {
        var w = Rifle();
        var shots = 0;
        for (var i = 0; i < 60; i++) // one second at 60 fps
        {
            if (w.Trigger(true) == FireResult.Fired) shots++;
            w.Update(1f / 60f);
        }
        Assert.InRange(shots, 12, 13); // 750 rpm = 12.5 / s
    }

    [Fact]
    public void ObstructedOrBusyWeaponDoesNotFire()
    {
        var w = Pistol();
        Assert.Equal(FireResult.Obstructed, w.Trigger(true, obstructed: true));
        w.Trigger(false);
        Assert.Equal(FireResult.Busy, w.Trigger(true, busy: true));
        Assert.Equal(17, w.Magazine);
    }

    [Fact]
    public void EmptyTriggerClicksAndStartsReload()
    {
        var w = Pistol();
        w.Magazine = 0;
        Assert.Equal(FireResult.Empty, w.Trigger(true));
        Assert.True(w.Reloading);
        Assert.True(w.ReloadFromEmpty);
    }

    [Fact]
    public void ReloadCountsAmmoWhenMagazineIsSeated()
    {
        var w = Rifle();
        w.Magazine = 0;
        w.StartReload();
        var seatedAt = -1f;
        var t = 0f;
        while (w.Reloading) { t += 0.01f; if (w.Update(0.01f)) seatedAt = t; }
        Assert.Equal(30, w.Magazine);
        Assert.Equal(90, w.Reserve);
        Assert.InRange(seatedAt, w.Definition.EmptyReloadSeconds * w.Definition.InsertAt - 0.02f, w.Definition.EmptyReloadSeconds * w.Definition.InsertAt + 0.02f);
    }

    [Fact]
    public void TacticalReloadKeepsChamberedRoundAndReturnsLeftovers()
    {
        var w = Rifle();
        w.Magazine = 10;
        w.StartReload();
        while (w.Reloading) w.Update(0.05f);
        Assert.Equal(31, w.Magazine);          // 30 + 1 in the chamber
        Assert.Equal(120 + 9 - 30, w.Reserve); // 9 loose rounds go back to the reserve
    }

    [Fact]
    public void CancelledReloadBeforeSeatingChangesNothing()
    {
        var w = Rifle();
        w.Magazine = 5;
        w.StartReload();
        w.Update(0.3f);
        w.CancelReload();
        Assert.False(w.Reloading);
        Assert.Equal(5, w.Magazine);
        Assert.Equal(120, w.Reserve);
    }

    [Fact]
    public void CantReloadFullOrWithoutReserve()
    {
        var w = Rifle();
        Assert.False(w.StartReload()); // full
        w.Magazine = 3; w.Reserve = 0;
        Assert.False(w.StartReload());
        w.InfiniteAmmo = true;
        Assert.True(w.StartReload());
    }

    [Fact]
    public void LastRoundsInReserveFillOnlyPartially()
    {
        var w = Pistol();
        w.Magazine = 0; w.Reserve = 5;
        w.StartReload();
        while (w.Reloading) w.Update(0.05f);
        Assert.Equal(5, w.Magazine);
        Assert.Equal(0, w.Reserve);
    }

    [Fact]
    public void SpreadGrowsWithBurstAndMovementAndShrinksWhenAimed()
    {
        var w = Rifle();
        var aimed = w.Spread(true, 0f);
        Assert.True(w.Spread(false, 0f) > aimed);
        Assert.True(w.Spread(true, 1f) > aimed);
        w.Trigger(true);
        Assert.True(w.Spread(true, 0f) > aimed);
        for (var i = 0; i < 100; i++) w.Update(0.05f);
        Assert.Equal(aimed, w.Spread(true, 0f), 3);
    }

    [Fact]
    public void RecoilKicksUpAndPartlySettles()
    {
        var d = WeaponCatalog.Pistol();
        var r = new RecoilModel();
        var (pitch, _) = r.Kick(d, 0.5f);
        Assert.Equal(d.RecoilPitch, pitch, 3);
        var settled = 0f;
        for (var i = 0; i < 200; i++) settled += r.Recover(d, 0.016f).Pitch;
        Assert.Equal(-d.RecoilPitch * d.RecoilRecovery, settled, 3);
    }

    [Fact]
    public void PullDuringCooldownFiresWhenReady()
    {
        var w = Pistol();
        Assert.Equal(FireResult.Fired, w.Trigger(true));
        w.Trigger(false);
        w.Update(0.05f);
        Assert.Equal(FireResult.Cooling, w.Trigger(true)); // tapped again too fast
        w.Trigger(false);
        var fired = false;
        for (var i = 0; i < 12 && !fired; i++) { w.Update(1f / 60f); fired = w.Trigger(false) == FireResult.Fired; }
        Assert.True(fired); // the quick second tap is not lost
        Assert.Equal(15, w.Magazine);
    }

    [Fact]
    public void PullWhileBusyFiresOnceFree_ButExpires()
    {
        var w = Pistol();
        Assert.Equal(FireResult.Busy, w.Trigger(true, busy: true)); // e.g. stopping a sprint
        w.Update(0.1f);
        Assert.Equal(FireResult.Fired, w.Trigger(true));

        var late = Pistol();
        late.Trigger(true, busy: true);
        late.Trigger(false, busy: true);
        late.Update(WeaponState.PullBufferSeconds + 0.05f);
        Assert.Equal(FireResult.None, late.Trigger(false)); // too late: no surprise shot
    }

    [Fact]
    public void QueuedPullFiresAndPullDuringReloadIsDropped()
    {
        var w = Pistol();
        w.QueuePull();
        Assert.Equal(FireResult.Fired, w.Trigger(false));
        w.Update(1f);
        w.StartReload();
        Assert.Equal(FireResult.Busy, w.Trigger(true));
        w.Trigger(false);
        while (w.Reloading) w.Update(0.05f);
        Assert.Equal(FireResult.None, w.Trigger(false));
    }
}
