namespace Muse.Core.Combat;

/// <summary>Body regions that can be hit. Head and Heart are instantly lethal to bullets.</summary>
public enum HitZone { Head, Heart, Chest, Abdomen, LeftArm, RightArm, LeftLeg, RightLeg }

public enum DamageType { Bullet, Explosion, Melee }

public enum VitalState
{
    Alive,
    /// <summary>Down and bleeding out; dies when the bleed-out timer runs out unless stabilised.</summary>
    Downed,
    /// <summary>Down but stabilised: no longer bleeding out (still out of the fight).</summary>
    Stabilised,
    Dead,
}

/// <param name="Organs">Organs/vessels the shot passed through (empty = flesh/bone only).
/// Null = no anatomical info (zone rules only).</param>
public sealed record Damage(HitZone Zone, DamageType Type, float Amount, IReadOnlyList<Organ>? Organs = null);

public sealed class HealthSettings
{
    public float MaxHealth { get; set; } = 100f;
    /// <summary>Seconds a downed character survives without help.</summary>
    public float BleedOutSeconds { get; set; } = 60f;
    /// <summary>Seconds of continuous help needed to stabilise a downed character.</summary>
    public float StabiliseSeconds { get; set; } = 4f;
    /// <summary>Each hit while downed takes this many seconds off the bleed-out timer.</summary>
    public float DownedHitPenaltySeconds { get; set; } = 15f;
    /// <summary>Explosions at or above this damage kill instantly (a close blast); weaker ones are normal damage.</summary>
    public float LethalExplosionDamage { get; set; } = 60f;

    public float ZoneMultiplier(HitZone zone) => zone switch
    {
        HitZone.Chest => 1.0f,
        HitZone.Abdomen => 0.9f,
        HitZone.LeftArm or HitZone.RightArm => 0.45f,
        HitZone.LeftLeg or HitZone.RightLeg => 0.55f,
        _ => 1.0f,
    };
}

/// <summary>
/// Universal health and death rules (the same for every character: VIP, soldiers, the
/// Leader, enemies, civilians):
/// - a bullet to the head or heart, or a lethal explosion, kills instantly;
/// - otherwise damage lowers health; at zero the character goes down and bleeds out
///   unless someone stabilises them in time;
/// - no warnings or timers before lethal threats (that's design, not code).
/// </summary>
public sealed class HealthModel
{
    public HealthModel(HealthSettings? settings = null)
    {
        Settings = settings ?? new HealthSettings();
        Health = Settings.MaxHealth;
    }

    public HealthSettings Settings { get; }
    public float Health { get; private set; }
    public VitalState State { get; private set; } = VitalState.Alive;
    public float BleedOutRemaining { get; private set; }
    public float StabiliseProgress { get; private set; }
    /// <summary>Debug: ignore all damage.</summary>
    public bool Invulnerable { get; set; }
    public string? CauseOfDeath { get; private set; }
    /// <summary>Current blood loss in health per second (0 when not bleeding or stabilised).</summary>
    public float BleedPerSecond { get; private set; }
    /// <summary>Organs hit so far (for wound readouts).</summary>
    public IReadOnlyList<Organ> Wounds => _wounds;
    private readonly List<Organ> _wounds = new();
    /// <summary>Why the character went down (e.g. "lower spine"), if not blood loss.</summary>
    public string? DownCause { get; private set; }

    public bool IsAlive => State == VitalState.Alive;
    public bool IsDown => State is VitalState.Downed or VitalState.Stabilised;
    public bool IsDead => State == VitalState.Dead;

    public event Action<VitalState>? StateChanged;

    public void Apply(Damage damage)
    {
        if (IsDead || Invulnerable || damage.Amount <= 0)
            return;

        if (damage.Type == DamageType.Explosion && damage.Amount >= Settings.LethalExplosionDamage)
        {
            Kill("explosion");
            return;
        }
        if (damage.Organs != null)
        {
            // Anatomical rules: what the shot actually passed through.
            foreach (var organ in damage.Organs)
                if (Anatomy.Effect(organ).Instant)
                {
                    Kill($"shot to the {Anatomy.Name(organ)}");
                    return;
                }
        }
        else if (damage.Type == DamageType.Bullet && damage.Zone is HitZone.Head or HitZone.Heart)
        {
            Kill($"shot to the {damage.Zone.ToString().ToLowerInvariant()}");
            return;
        }

        if (damage.Organs != null && damage.Type == DamageType.Bullet)
        {
            var bleed = damage.Organs.Count == 0 ? Anatomy.FleshBleedPerSecond : 0f;
            var collapse = false;
            foreach (var organ in damage.Organs)
            {
                var e = Anatomy.Effect(organ);
                bleed += e.BleedPerSecond;
                collapse |= e.Collapse;
                if (!_wounds.Contains(organ)) _wounds.Add(organ);
            }
            if (State != VitalState.Stabilised || bleed > 0)
                BleedPerSecond += bleed;
            if (collapse && IsAlive)
            {
                Health = Math.Max(0f, Health - damage.Amount * Settings.ZoneMultiplier(damage.Zone));
                DownCause = "spine injury";
                GoDown(keepHealth: true);
                return;
            }
        }

        if (IsDown)
        {
            // Further wounds while down shorten the time left (and undo stabilisation).
            BleedOutRemaining = Math.Max(0f, BleedOutRemaining - Settings.DownedHitPenaltySeconds);
            StabiliseProgress = 0f;
            SetState(VitalState.Downed);
            if (BleedOutRemaining <= 0f)
                Kill("bled out");
            return;
        }

        Health = Math.Max(0f, Health - damage.Amount * Settings.ZoneMultiplier(damage.Zone));
        if (Health <= 0f)
            GoDown();
    }

    /// <summary>Advance time: bleeding out while downed.</summary>
    public void Tick(float dt)
    {
        if (State == VitalState.Alive && BleedPerSecond > 0f)
        {
            Health = Math.Max(0f, Health - BleedPerSecond * dt);
            if (Health <= 0f)
                GoDown();
            return;
        }
        if (State != VitalState.Downed)
            return;
        // Heavy bleeding shortens the time left (1x at no bleed, faster with severe wounds).
        BleedOutRemaining -= dt * (1f + BleedPerSecond / 10f);
        if (BleedOutRemaining <= 0f)
        {
            BleedOutRemaining = 0f;
            Kill("bled out");
        }
    }

    /// <summary>Someone is treating this character for <paramref name="dt"/> seconds. Returns true when stabilised.</summary>
    public bool Stabilise(float dt)
    {
        if (State != VitalState.Downed)
            return State == VitalState.Stabilised;
        StabiliseProgress += dt;
        if (StabiliseProgress < Settings.StabiliseSeconds)
            return false;
        BleedPerSecond = 0f; // treatment stops the bleeding
        SetState(VitalState.Stabilised);
        return true;
    }

    /// <summary>Treatment interrupted: progress is lost.</summary>
    public void CancelStabilise()
    {
        if (State == VitalState.Downed)
            StabiliseProgress = 0f;
    }

    public void GoDown() => GoDown(false);

    public void GoDown(bool keepHealth)
    {
        if (IsDead || IsDown)
            return;
        if (!keepHealth) Health = 0f;
        BleedOutRemaining = Settings.BleedOutSeconds;
        StabiliseProgress = 0f;
        SetState(VitalState.Downed);
    }

    public void Kill(string cause)
    {
        if (IsDead)
            return;
        Health = 0f;
        CauseOfDeath = cause;
        SetState(VitalState.Dead);
    }

    /// <summary>Debug / mission restart.</summary>
    public void Reset()
    {
        Health = Settings.MaxHealth;
        BleedPerSecond = 0f;
        _wounds.Clear();
        DownCause = null;
        BleedOutRemaining = 0f;
        StabiliseProgress = 0f;
        CauseOfDeath = null;
        SetState(VitalState.Alive);
    }

    private void SetState(VitalState state)
    {
        if (State == state)
            return;
        State = state;
        StateChanged?.Invoke(state);
    }
}
