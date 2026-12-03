using Godot;
using Muse.Core.Combat;

namespace Muse.Combat;

/// <summary>Gives a character health under the universal death rules (see HealthModel).</summary>
public partial class HealthComponent : Node
{
    public HealthModel Model { get; } = new();
    public string DisplayName { get; set; } = "Character";

    [Signal] public delegate void StateChangedEventHandler(int state);
    [Signal] public delegate void DamagedEventHandler(int zone, float amount);

    public override void _Ready() => Model.StateChanged += s => EmitSignal(SignalName.StateChanged, (int)s);

    public override void _PhysicsProcess(double delta) => Model.Tick((float)delta);

    public void TakeDamage(Damage damage)
    {
        Model.Apply(damage);
        EmitSignal(SignalName.Damaged, (int)damage.Zone, damage.Amount);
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
