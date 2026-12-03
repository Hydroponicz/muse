using Godot;
using Muse.Characters;
using Muse.Core.Combat;

namespace Muse.Combat;

/// <summary>
/// A non-player character with a model, health and hitboxes (used for firing-range dummies
/// now; the base for VIPs/enemies later). Shows a status label and a placeholder pose for
/// downed/dead until the downed animations and ragdolls arrive.
/// </summary>
public partial class CombatCharacter : Node3D
{
    public CharacterModel Model { get; private set; } = null!;
    public HealthComponent Health { get; private set; } = null!;
    public HitBoxRig HitBoxes { get; private set; } = null!;
    public string DisplayName { get; set; } = "Dummy";

    private Label3D _label = null!;
    private Vector3 _home;

    public override void _Ready()
    {
        _home = GlobalPosition;
        Model = new CharacterModel { Name = "Model" };
        AddChild(Model);
        Health = new HealthComponent { Name = "Health", DisplayName = DisplayName };
        AddChild(Health);
        _label = new Label3D { Position = Vector3.Up * 2.15f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 26, OutlineSize = 8, NoDepthTest = true };
        AddChild(_label);
        Health.StateChanged += _ => UpdatePose();
        Callable.From(() =>
        {
            HitBoxes = new HitBoxRig { Name = "HitBoxes", Skeleton = Model.Skeleton!, Health = Health };
            AddChild(HitBoxes);
        }).CallDeferred();
    }

    public override void _Process(double delta)
    {
        _label.Text = Health.StatusText;
        _label.Modulate = Health.Model.State switch
        {
            VitalState.Alive => Colors.White,
            VitalState.Downed => new Color(1f, 0.55f, 0.2f),
            VitalState.Stabilised => new Color(0.4f, 0.9f, 1f),
            _ => new Color(1f, 0.25f, 0.25f),
        };
    }

    public void Reset()
    {
        Health.Model.Reset();
        GlobalPosition = _home;
        UpdatePose();
    }

    /// <summary>Placeholder poses until the downed animations (and ragdolls, task 1.7) exist.</summary>
    private void UpdatePose()
    {
        var m = Health.Model;
        Model.Stance = m.IsAlive ? ModelStance.Stand : ModelStance.Crouch;
        Model.Speed = 0;
        Model.RotationDegrees = m.IsDead ? new Vector3(-85, 0, 0) : Vector3.Zero; // tipped over = dead
        Model.Position = m.IsDead ? new Vector3(0, 0.2f, 0) : Vector3.Zero;
    }
}
