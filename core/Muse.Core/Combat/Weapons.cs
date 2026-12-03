namespace Muse.Core.Combat;

public enum WeaponClass { Rifle, Pistol }

public enum FireMode
{
    /// <summary>One shot per trigger pull.</summary>
    Semi,
    /// <summary>Fires continuously while the trigger is held.</summary>
    Auto,
}

/// <summary>Tunable stats of a weapon type (data, so new weapons need no code).</summary>
public sealed class WeaponDefinition
{
    public string Name { get; set; } = "Weapon";
    public WeaponClass Class { get; set; }
    public FireMode FireMode { get; set; } = FireMode.Semi;
    public int MagazineSize { get; set; } = 30;
    /// <summary>Spare rounds carried at the start (in magazines).</summary>
    public int StartingReserve { get; set; } = 90;
    /// <summary>A round stays in the chamber on a reload before the magazine is empty (capacity + 1).</summary>
    public bool ChamberRound { get; set; } = true;
    public float RoundsPerMinute { get; set; } = 600f;
    public float Damage { get; set; } = 35f;
    public float Range { get; set; } = 300f;

    /// <summary>Camera kick per shot, degrees up.</summary>
    public float RecoilPitch { get; set; } = 1.2f;
    /// <summary>Random sideways kick per shot, ± degrees.</summary>
    public float RecoilYaw { get; set; } = 0.35f;
    /// <summary>Share of the accumulated kick that settles back on its own (0 = none, 1 = all).</summary>
    public float RecoilRecovery { get; set; } = 0.6f;
    /// <summary>How fast the kick settles back, degrees per second.</summary>
    public float RecoilRecoverySpeed { get; set; } = 8f;

    /// <summary>Random spread cone (half angle, degrees) when aimed / from the hip.</summary>
    public float AimSpread { get; set; } = 0.3f;
    public float HipSpread { get; set; } = 2.5f;
    /// <summary>Extra spread per shot in a burst, and how fast it fades (degrees / second).</summary>
    public float BloomPerShot { get; set; } = 0.25f;
    public float BloomMax { get; set; } = 2f;
    public float BloomDecay { get; set; } = 4f;
    /// <summary>Extra spread while moving at full speed (scaled by speed fraction).</summary>
    public float MovingSpread { get; set; } = 1f;

    public float ReloadSeconds { get; set; } = 2.2f;
    /// <summary>Reload from empty (also releases the bolt / racks the slide).</summary>
    public float EmptyReloadSeconds { get; set; } = 2.6f;
    /// <summary>Point in the reload (0..1) where the new magazine is seated and the ammo counts.</summary>
    public float InsertAt { get; set; } = 0.7f;
    public float DrawSeconds { get; set; } = 0.45f;
    public float HolsterSeconds { get; set; } = 0.35f;

    public float FireInterval => 60f / MathF.Max(RoundsPerMinute, 1f);
    public int Capacity(bool chambered) => MagazineSize + (ChamberRound && chambered ? 1 : 0);
}

/// <summary>Built-in weapon stats (placeholders, tuned through playtesting).</summary>
public static class WeaponCatalog
{
    /// <summary>5.56 carbine: full auto, 30 rounds.</summary>
    public static WeaponDefinition Carbine() => new()
    {
        Name = "Carbine", Class = WeaponClass.Rifle, FireMode = FireMode.Auto, MagazineSize = 30, StartingReserve = 120,
        RoundsPerMinute = 750f, Damage = 40f, RecoilPitch = 0.9f, RecoilYaw = 0.3f, AimSpread = 0.25f, HipSpread = 2.5f,
        ReloadSeconds = 2.3f, EmptyReloadSeconds = 2.8f, DrawSeconds = 0.55f, HolsterSeconds = 0.45f,
    };

    /// <summary>9 mm pistol: semi-auto, 17 rounds.</summary>
    public static WeaponDefinition Pistol() => new()
    {
        Name = "Pistol", Class = WeaponClass.Pistol, FireMode = FireMode.Semi, MagazineSize = 17, StartingReserve = 51,
        RoundsPerMinute = 400f, Damage = 28f, Range = 120f, RecoilPitch = 2.2f, RecoilYaw = 0.5f, AimSpread = 0.4f, HipSpread = 2f,
        BloomPerShot = 0.35f, ReloadSeconds = 1.6f, EmptyReloadSeconds = 1.9f, DrawSeconds = 0.35f, HolsterSeconds = 0.3f,
    };
}

public enum FireResult
{
    /// <summary>Trigger not pulled (or semi-auto trigger still held from the last shot).</summary>
    None,
    Fired,
    /// <summary>Trigger pulled on an empty magazine: dry click (a reload starts if there is spare ammo).</summary>
    Empty,
    /// <summary>Between shots (rate of fire).</summary>
    Cooling,
    /// <summary>Reloading or switching weapons.</summary>
    Busy,
    /// <summary>The barrel is against a wall: weapon pulled in, can't fire.</summary>
    Obstructed,
}

/// <summary>
/// One carried weapon: ammo, rate of fire, reloading, spread. Engine-independent; the game
/// layer feeds trigger input and time, and plays the result (shot, click, reload animation).
/// </summary>
public sealed class WeaponState
{
    public WeaponState(WeaponDefinition definition)
    {
        Definition = definition;
        Magazine = definition.MagazineSize;
        Reserve = definition.StartingReserve;
    }

    public WeaponDefinition Definition { get; }
    public int Magazine { get; set; }
    public int Reserve { get; set; }
    public bool InfiniteAmmo { get; set; }

    public bool Reloading { get; private set; }
    /// <summary>This reload started from empty (longer: bolt release / slide).</summary>
    public bool ReloadFromEmpty { get; private set; }
    public float ReloadElapsed { get; private set; }
    public float ReloadDuration => ReloadFromEmpty ? Definition.EmptyReloadSeconds : Definition.ReloadSeconds;
    public float ReloadProgress => Reloading ? Math.Clamp(ReloadElapsed / ReloadDuration, 0f, 1f) : 0f;
    /// <summary>The new magazine is in (ammo already counted) for the current reload.</summary>
    public bool MagazineSeated { get; private set; }

    public float Bloom { get; private set; }
    public int ShotsFired { get; private set; }
    private float _cooldown;
    private bool _triggerWasHeld;
    /// <summary>A trigger pull that couldn't fire yet (between shots, stopping a sprint, turning
    /// toward the aim): it fires as soon as possible within this many seconds, so no pull is lost.</summary>
    private float _pullBuffer;
    public const float PullBufferSeconds = 0.3f;

    /// <summary>Remember a trigger pull made while the caller couldn't pass it on yet.</summary>
    public void QueuePull() => _pullBuffer = PullBufferSeconds;

    public bool IsEmpty => Magazine <= 0;
    public bool CanReload => !Reloading && (Reserve > 0 || InfiniteAmmo) && Magazine < Definition.MagazineSize; // a full magazine (with or without a chambered extra) needs no reload

    /// <summary>Advance timers. Returns true on the frame the magazine is seated (ammo counted).</summary>
    public bool Update(float dt)
    {
        // May dip slightly below zero so the rate of fire doesn't depend on the frame rate.
        _cooldown = MathF.Max(-0.034f, _cooldown - dt);
        _pullBuffer = MathF.Max(0f, _pullBuffer - dt);
        Bloom = MathF.Max(0f, Bloom - Definition.BloomDecay * dt);
        if (!Reloading)
            return false;
        ReloadElapsed += dt;
        var seated = false;
        if (!MagazineSeated && ReloadElapsed >= Definition.InsertAt * ReloadDuration)
        {
            SeatMagazine();
            seated = true;
        }
        if (ReloadElapsed >= ReloadDuration)
            Reloading = false;
        return seated;
    }

    /// <param name="held">Trigger is pulled this frame.</param>
    /// <param name="busy">Switching weapons or otherwise unable to shoot.</param>
    /// <param name="obstructed">Barrel against a wall.</param>
    public FireResult Trigger(bool held, bool busy = false, bool obstructed = false)
    {
        var pressed = held && !_triggerWasHeld;
        _triggerWasHeld = held;
        if (pressed)
            _pullBuffer = PullBufferSeconds;
        var pulled = _pullBuffer > 0f;
        if (!held && !pulled)
            return FireResult.None;
        if (Definition.FireMode == FireMode.Semi && !pulled)
            return FireResult.None;
        if (Reloading)
        {
            _pullBuffer = 0f;
            return pressed ? FireResult.Busy : FireResult.None;
        }
        if (busy)
            return pressed ? FireResult.Busy : FireResult.None; // the pull stays buffered
        if (obstructed)
        {
            _pullBuffer = 0f;
            return pressed ? FireResult.Obstructed : FireResult.None;
        }
        if (_cooldown > 0f)
            return FireResult.Cooling;
        _pullBuffer = 0f;
        if (IsEmpty)
        {
            if (!pressed && !pulled)
                return FireResult.None; // one click per pull, not a stream
            StartReload();
            return FireResult.Empty;
        }
        Magazine--;
        ShotsFired++;
        _cooldown += Definition.FireInterval; // carries the leftover fraction of a frame
        Bloom = MathF.Min(Definition.BloomMax, Bloom + Definition.BloomPerShot);
        return FireResult.Fired;
    }

    public bool StartReload()
    {
        if (!CanReload)
            return false;
        Reloading = true;
        ReloadFromEmpty = Magazine <= 0;
        ReloadElapsed = 0f;
        MagazineSeated = false;
        return true;
    }

    /// <summary>Stop a reload (e.g. switching weapons). Before the magazine is seated nothing changes.</summary>
    public void CancelReload()
    {
        Reloading = false;
        ReloadElapsed = 0f;
    }

    private void SeatMagazine()
    {
        MagazineSeated = true;
        // The old magazine is dropped with whatever was left in it, except a chambered round.
        var chambered = Definition.ChamberRound && Magazine > 0 ? 1 : 0;
        var wanted = Definition.MagazineSize;
        var taken = InfiniteAmmo ? wanted : Math.Min(wanted, Reserve + Math.Max(0, Magazine - chambered));
        if (!InfiniteAmmo)
        {
            // Rounds left in the dropped magazine go back to the reserve (magazines are kept).
            Reserve += Math.Max(0, Magazine - chambered);
            Reserve -= taken;
        }
        Magazine = chambered + taken;
    }

    /// <summary>Spread cone half-angle in degrees for the next shot.</summary>
    /// <param name="aiming">Aiming down the sights.</param>
    /// <param name="moveFraction">0 = standing still, 1 = moving at full speed.</param>
    public float Spread(bool aiming, float moveFraction)
    {
        var d = Definition;
        return (aiming ? d.AimSpread : d.HipSpread) + Bloom + d.MovingSpread * Math.Clamp(moveFraction, 0f, 1f) * (aiming ? 0.5f : 1f);
    }
}

/// <summary>
/// Camera recoil: each shot kicks the view up (and a little sideways); part of the kick settles
/// back over time, the rest the player pulls down themselves (Max Payne 3 style: punchy but
/// controllable). Returns view changes in degrees to apply to the camera.
/// </summary>
public sealed class RecoilModel
{
    /// <summary>Kick still waiting to settle back (degrees).</summary>
    public float PendingPitch { get; private set; }
    public float PendingYaw { get; private set; }

    public (float Pitch, float Yaw) Kick(WeaponDefinition d, float random01)
    {
        var yaw = (random01 * 2f - 1f) * d.RecoilYaw;
        PendingPitch += d.RecoilPitch * d.RecoilRecovery;
        PendingYaw += yaw * d.RecoilRecovery;
        return (d.RecoilPitch, yaw);
    }

    /// <summary>Settle part of the kick back. Returns the view change for this frame.</summary>
    public (float Pitch, float Yaw) Recover(WeaponDefinition d, float dt)
    {
        var step = d.RecoilRecoverySpeed * dt;
        var p = MathF.Min(PendingPitch, step);
        var y = Math.Clamp(PendingYaw, -step, step);
        PendingPitch -= p;
        PendingYaw -= y;
        return (-p, -y);
    }

    public void Reset() { PendingPitch = 0f; PendingYaw = 0f; }
}
