using Godot;
using Muse.Core.Combat;

namespace Muse.Combat;

/// <summary>A hit with where it landed and which way it was travelling (for reactions and ragdolls).</summary>
public readonly record struct HitInfo(Damage Damage, Vector3 Point, Vector3 Direction);

/// <summary>Gives a character health under the universal death rules (see HealthModel).</summary>
public partial class HealthComponent : Node
{
    public HealthModel Model { get; } = new();
    public string DisplayName { get; set; } = "Character";

    [Signal] public delegate void StateChangedEventHandler(int state);
    [Signal] public delegate void DamagedEventHandler(int zone, float amount);

    public override void _Ready() => Model.StateChanged += s => EmitSignal(SignalName.StateChanged, (int)s);

    public override void _PhysicsProcess(double delta) => Model.Tick((float)delta);

    /// <summary>Raised after every hit (after the damage is applied), with where and which way.</summary>
    public event System.Action<HitInfo>? Hit;
    /// <summary>The most recent hit (e.g. the one that killed: its direction pushes the ragdoll).</summary>
    public HitInfo? LastHit { get; private set; }
    /// <summary>When <see cref="LastHit"/> landed (engine ticks, ms).</summary>
    public ulong LastHitAt { get; private set; }
    /// <summary>True if the last hit landed within <paramref name="seconds"/> (it caused what just happened).</summary>
    public bool HitRecently(float seconds = 0.25f) => LastHit != null && Time.GetTicksMsec() - LastHitAt <= (ulong)(seconds * 1000f);

    public void TakeDamage(Damage damage) => TakeDamage(damage, GetParent<Node3D>().GlobalPosition + Vector3.Up, Vector3.Zero);

    /// <param name="point">Where it landed (world).</param>
    /// <param name="direction">Which way the bullet / blast was travelling (world, unit; zero = unknown).</param>
    public void TakeDamage(Damage damage, Vector3 point, Vector3 direction)
    {
        var info = new HitInfo(damage, point, direction);
        LastHit = info;
        LastHitAt = Time.GetTicksMsec();
        Model.Apply(damage);
        EmitSignal(SignalName.Damaged, (int)damage.Zone, damage.Amount);
        Hit?.Invoke(info);
    }

    /// <summary>Short status for labels: "Alive 75", "DOWNED 42s", "Stabilised", "DEAD (shot to the head)".</summary>
    public string StatusText => Model.State switch
    {
        VitalState.Alive => $"{DisplayName}  {Model.Health:0}" + (Model.BleedPerSecond > 0 ? $"  bleeding {Model.BleedPerSecond:0.#}/s" : ""),
        VitalState.Downed => $"{DisplayName}  DOWNED{(Model.DownCause != null ? $" ({Model.DownCause})" : "")}  {Model.BleedOutRemaining:0}s" +
                             (Model.StabiliseProgress > 0 ? $"  treating {Model.StabiliseProgress / Model.Settings.StabiliseSeconds * 100:0}%" : ""),
        VitalState.Stabilised => $"{DisplayName}  STABILISED",
        _ => $"{DisplayName}  DEAD ({Model.CauseOfDeath})",
    };
}
