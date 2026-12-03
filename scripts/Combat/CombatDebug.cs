using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Muse.Core.Combat;
using Muse.Core.Debug;
using Muse.Core.Input;
using Muse.Debug;
using Muse.Player;

namespace Muse.Combat;

/// <summary>
/// Combat test tools: explosions at the crosshair, stabilising downed characters by holding
/// Interact, player health, hitbox/organ display, test shots for the self-test, and the
/// combat HUD (health, last hit). The player's weapons are <see cref="PlayerWeapons"/>.
/// </summary>
public partial class CombatDebug : Node
{
    public PlayerCharacter Player { get; set; } = null!;
    /// <summary>Damage of the self-test's scripted shots.</summary>
    public float ShotDamage { get; set; } = 34f;
    public float StabiliseRange { get; set; } = 1.6f;

    public string LastHit { get; private set; } = "";
    public CombatCharacter? Treating { get; private set; }

    private readonly List<IDisposable> _commands = new();
    private Label _hud = null!;
    private bool _showBoxes, _showOrgans;

    public override void _Ready()
    {
        var layer = new CanvasLayer();
        AddChild(layer);
        _hud = new Label { AnchorLeft = 1, AnchorRight = 1, AnchorTop = 1, AnchorBottom = 1, OffsetLeft = -520, OffsetTop = -120, OffsetRight = -20, OffsetBottom = -20, HorizontalAlignment = HorizontalAlignment.Right, MouseFilter = Control.MouseFilterEnum.Ignore };
        _hud.AddThemeColorOverride("font_outline_color", Colors.Black);
        _hud.AddThemeConstantOverride("outline_size", 6);
        _hud.AddThemeFontSizeOverride("font_size", 20);
        layer.AddChild(_hud);

        var r = DebugCommands.Registry;
        void Add(DebugCommand c) => _commands.Add(r.Register(c));
        Add(DebugCommand.Toggle("Combat", "Show hitboxes", () => _showBoxes, v => { _showBoxes = v; foreach (var rig in Rigs()) rig.SetVisible(v); }, "Body-part zones (head, chest, arms, legs...)"));
        Add(DebugCommand.Toggle("Combat", "Show organs", () => _showOrgans, v => { _showOrgans = v; foreach (var rig in Rigs()) rig.SetOrgansVisible(v); },
            "Organs inside the body: red = instant death (brain, heart), purple = spine, orange = arteries, yellow = lungs/liver/kidneys"));
        Add(DebugCommand.Action("Combat", "Explosion at crosshair", () => Explode(Player.CameraRig.AimPoint(200f, 1), 100f, 8f), "Lethal within ~3 m, weaker further out, nothing past 8 m"));
        Add(DebugCommand.Action("Combat", "Reset dummies", () => { foreach (var d in Dummies()) d.Reset(); }));
        Add(DebugCommand.Action("Combat", "Down all dummies", () => { foreach (var d in Dummies()) d.Health.Model.GoDown(); }));
        Add(DebugCommand.Slider("Combat", "Bleed-out seconds", () => Player.Health.Model.Settings.BleedOutSeconds, v => { Player.Health.Model.Settings.BleedOutSeconds = v; foreach (var d in Dummies()) d.Health.Model.Settings.BleedOutSeconds = v; }, 5f, 180f, 5f));
        Add(DebugCommand.Toggle("Player", "God mode", () => Player.Health.Model.Invulnerable, v => Player.Health.Model.Invulnerable = v));
        Add(DebugCommand.Action("Player", "Hurt player (chest 25)", () => Player.Health.TakeDamage(new Damage(HitZone.Chest, DamageType.Bullet, 25f))));
        Add(DebugCommand.Action("Player", "Down player", () => Player.Health.Model.GoDown()));
        Add(DebugCommand.Action("Player", "Kill player (headshot)", () => Player.Health.TakeDamage(new Damage(HitZone.Head, DamageType.Bullet, 1f))));
        Add(DebugCommand.Action("Player", "Revive player", () => Player.Health.Model.Reset()));
    }

    public override void _EnterTree() => Ballistics.Reported += OnBullet;

    private void OnBullet(string what)
    {
        LastHit = what;
        if (what is not ("miss" or "wall"))
            DebugMenu.Instance?.Log($"Hit {what}");
    }

    public override void _ExitTree()
    {
        Ballistics.Reported -= OnBullet;
        foreach (var c in _commands) c.Dispose();
    }



    public override void _PhysicsProcess(double delta)
    {
        UpdateStabilising((float)delta);
        var p = Player.Health;
        _hud.Text = (p.Model.State switch
        {
            VitalState.Alive => $"Health {p.Model.Health:0}",
            VitalState.Downed => $"DOWNED: bleeding out {p.Model.BleedOutRemaining:0}s",
            VitalState.Stabilised => "DOWN (stabilised)",
            _ => $"DEAD: {p.Model.CauseOfDeath}   (Debug → Player → Revive)",
        }) + (LastHit.Length > 0 ? $"\nLast hit: {LastHit}" : "") +
                    (Treating != null ? $"\nStabilising {Treating.DisplayName}: {Treating.Health.Model.StabiliseProgress / Treating.Health.Model.Settings.StabiliseSeconds * 100:0}%" : "");
    }

    /// <summary>Scripted shot along the aim laser's path (self-test).</summary>
    public HitZone? Shoot()
    {
        var (from, to, _, _) = Player.ShotPath(1 | HitBoxRig.HitBoxLayer);
        return ShootRay(from, to + (to - from).Normalized() * 0.05f);
    }

    /// <summary>Scripted shot between two points (self-test).</summary>
    public HitZone? ShootRay(Vector3 from, Vector3 target) =>
        Ballistics.Fire(GetViewport().GetWorld3D(), from, target - from, 300f, ShotDamage, Player.Rigs.Select(b => b.GetRid())).Zone;

    public void Explode(Vector3 at, float maxDamage, float radius)
    {
        foreach (var h in All<HealthComponent>())
        {
            var owner = h.GetParent<Node3D>();
            var d = owner.GlobalPosition.DistanceTo(at);
            if (d > radius) continue;
            // Full damage within 1.5 m, then a steep (squared) falloff: lethal (>= 60) only
            // within ~2.5 m, badly hurt at ~4 m, nothing at the edge of the radius.
            var t = 1f - Mathf.Clamp((d - 1.5f) / (radius - 1.5f), 0f, 1f);
            var dmg = maxDamage * t * t;
            h.TakeDamage(new Damage(HitZone.Chest, DamageType.Explosion, dmg));
        }
        DebugMenu.Instance?.Log($"Explosion at {at.Snapped(Vector3.One * 0.1f)}");
    }

    private void UpdateStabilising(float dt)
    {
        var nearest = Dummies().Where(d => d.Health.Model.State == VitalState.Downed)
            .OrderBy(d => d.GlobalPosition.DistanceTo(Player.GlobalPosition))
            .FirstOrDefault(d => d.GlobalPosition.DistanceTo(Player.GlobalPosition) <= StabiliseRange);
        Player.Treating = nearest != null && Player.Health.Model.IsAlive && Input.IsActionPressed(GameActions.Interact);
        if (Player.Treating)
        {
            Treating = nearest;
            // Face the casualty while treating.
            var to = nearest!.GlobalPosition - Player.GlobalPosition;
            if (to.LengthSquared() > 0.01f)
                Player.Rotation = new Vector3(0, Mathf.Atan2(-to.X, -to.Z), 0);
            if (nearest.Health.Model.Stabilise(dt))
                Treating = null;
        }
        else
        {
            Treating?.Health.Model.CancelStabilise();
            Treating = null;
        }
    }

    // (Godot's FindChildren type filter doesn't match C# script classes, so walk the tree.)
    private IEnumerable<T> All<T>() where T : Node => Walk(GetTree().Root).OfType<T>();
    private static IEnumerable<Node> Walk(Node n)
    {
        yield return n;
        foreach (var c in n.GetChildren())
            foreach (var d in Walk(c))
                yield return d;
    }
    private IEnumerable<CombatCharacter> Dummies() => All<CombatCharacter>();
    private IEnumerable<HitBoxRig> Rigs() => All<HitBoxRig>();
}
