using Godot;
using Muse.Characters;
using Muse.Core.Combat;

namespace Muse.Combat;

/// <summary>
/// A non-player character with a model, health and hitboxes (used for firing-range dummies
/// now; the base for VIPs/enemies later). Shows a status label; reacts to hits and goes limp
/// (ragdoll) on death.
/// </summary>
public partial class CombatCharacter : Node3D, IDeadBody
{
    public CharacterModel Model { get; private set; } = null!;
    public HealthComponent Health { get; private set; } = null!;
    public HitBoxRig HitBoxes { get; private set; } = null!;
    public string DisplayName { get; set; } = "Dummy";
    /// <summary>Status label above the head.</summary>
    public bool ShowLabel { get; set; } = true;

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
        Health.Hit += hit => BodyReactions.OnHit(Model, Health, hit, playClips: true);
        Callable.From(() =>
        {
            HitBoxes = new HitBoxRig { Name = "HitBoxes", Skeleton = Model.Skeleton!, Health = Health };
            AddChild(HitBoxes);
        }).CallDeferred();
    }

    public override void _Process(double delta)
    {
        _label.Visible = ShowLabel;
        _label.Text = Health.StatusText;
        _label.Modulate = Health.Model.State switch
        {
            VitalState.Alive => Colors.White,
            VitalState.Downed => new Color(1f, 0.55f, 0.2f),
            VitalState.Stabilised => new Color(0.4f, 0.9f, 1f),
            _ => new Color(1f, 0.25f, 0.25f),
        };
    }

    /// <summary>True once the body was cleared away by the body limit / lifetime (until reset).</summary>
    public bool Removed { get; private set; }

    public void Reset()
    {
        BodyManager.Instance.Unregister(this);
        Model.Ragdoll?.Stop();
        Model.Reactions?.Clear();
        if (Removed)
        {
            Removed = false;
            Visible = true;
            if (HitBoxes != null) HitBoxes.ProcessMode = ProcessModeEnum.Inherit;
        }
        _wasDead = false;
        Health.Model.Reset();
        GlobalPosition = _home;
        UpdatePose();
    }

    /// <summary>Body limit / lifetime reached: hide the dummy (and its hitboxes) until reset.</summary>
    public void RemoveBody()
    {
        Model.Ragdoll?.Stop();
        Removed = true;
        Visible = false;
        if (HitBoxes != null) HitBoxes.ProcessMode = ProcessModeEnum.Disabled;
    }

    private bool _wasDead;

    /// <summary>Stance from the health state; on death the body goes limp (ragdoll) and joins the body limit.</summary>
    private void UpdatePose()
    {
        var m = Health.Model;
        Model.Stance = m.IsAlive ? ModelStance.Stand : ModelStance.Down;
        Model.Lifeless = m.IsDead;
        Model.Speed = 0;
        if (m.IsDead && !_wasDead)
        {
            _wasDead = true;
            BodyReactions.OnDied(Model, Health, Vector3.Zero);
            BodyManager.Instance.Register(this);
        }
    }
}
