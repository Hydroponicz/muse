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
        Add(DebugCommand.Action("Player", "Hit player: leg", () => HitPlayer(HitZone.LeftLeg, 20f), "Leg jolt + stumble (slow, no sprint)"));
        Add(DebugCommand.Action("Player", "Hit player: arm", () => HitPlayer(HitZone.RightArm, 15f), "Arm flinch + aim kick"));
        Add(DebugCommand.Action("Player", "Hit player: chest", () => HitPlayer(HitZone.Chest, 20f), "Torso jolt + camera shake"));
        RegisterBodyCommands(Add);
    }

    /// <summary>Hit the player from the front (as if shot by someone ahead).</summary>
    private void HitPlayer(HitZone zone, float amount)
    {
        var forward = -Player.GlobalBasis.Z;
        var at = Player.GlobalPosition + Vector3.Up * (zone is HitZone.LeftLeg or HitZone.RightLeg ? 0.5f : 1.35f);
        Player.Health.TakeDamage(new Damage(zone, DamageType.Bullet, amount), at, -forward);
    }

    private void RegisterBodyCommands(Action<DebugCommand> add)
    {
        var bs = BodyManager.Settings;
        void Preset(BodySettings p) { bs.MaxBodies = p.MaxBodies; bs.LifetimeSeconds = p.LifetimeSeconds; bs.SettleSeconds = p.SettleSeconds; BodyManager.Instance.Enforce(); LogBodies(); }
        add(DebugCommand.Toggle("Bodies", "Ragdolls", () => BodyManager.RagdollsEnabled, v => BodyManager.RagdollsEnabled = v, "Off: the dead keep the collapse animation"));
        add(DebugCommand.Slider("Bodies", "Max bodies", () => bs.MaxBodies, v => { bs.MaxBodies = (int)v; BodyManager.Instance.Enforce(); }, 0f, 100f, 1f, "Most bodies kept in the level; the oldest is removed first"));
        add(DebugCommand.Slider("Bodies", "Body lifetime (s)", () => bs.LifetimeSeconds, v => { bs.LifetimeSeconds = v; BodyManager.Instance.Enforce(); }, 0f, 1200f, 10f, "Seconds a body stays (0 = until the limit pushes it out)"));
        add(DebugCommand.Slider("Bodies", "Settle time (s)", () => bs.SettleSeconds, v => bs.SettleSeconds = v, 1f, 10f, 0.5f, "Seconds of physics before a body freezes in place (frozen bodies cost nothing)"));
        add(DebugCommand.Action("Bodies", "Preset: Low", () => Preset(BodySettings.Low()), "8 bodies, 1 minute, settle 2.5 s"));
        add(DebugCommand.Action("Bodies", "Preset: Medium", () => Preset(BodySettings.Medium()), "20 bodies, 3 minutes, settle 3 s"));
        add(DebugCommand.Action("Bodies", "Preset: High (default)", () => Preset(BodySettings.High()), "40 bodies, 10 minutes, settle 4 s"));
        add(DebugCommand.Action("Bodies", "Spawn & kill 10 dummies", () => SpawnAndKill(10), "Stress test: 10 dummies in front of you, shot dead"));
        add(DebugCommand.Action("Bodies", "Kill all dummies", KillAll, "Headshot every dummy from your direction"));
        add(DebugCommand.Action("Bodies", "Remove all bodies", () => { BodyManager.Instance.RemoveAll(); LogBodies(); }));
        add(DebugCommand.Action("Bodies", "Delete spawned dummies", () => { foreach (var d in Dummies().Where(d => d.Name.ToString().StartsWith("Spawned")).ToList()) { BodyManager.Instance.Unregister(d); d.QueueFree(); } }));
        add(DebugCommand.Action("Bodies", "Show body count", LogBodies));
        add(DebugCommand.Toggle("Hit reactions", "Hit reactions", () => BodyReactions.ReactionsEnabled, v => BodyReactions.ReactionsEnabled = v, "Body jolts when hit (everyone)"));
        add(DebugCommand.Action("Hit reactions", "Hit dummies: chest", () => HitDummies(HitZone.Chest, 30f), "Strong torso hit from your direction (stagger)"));
        add(DebugCommand.Action("Hit reactions", "Hit dummies: arm", () => HitDummies(HitZone.RightArm, 12f), "Light hit (flinch)"));
        add(DebugCommand.Action("Hit reactions", "Hit dummies: leg", () => HitDummies(HitZone.LeftLeg, 15f), "Leg hit (knee buckles)"));
        add(DebugCommand.Slider("Hit reactions", "Jolt strength", () => BodyReactions.ReactionStrength, v => BodyReactions.ReactionStrength = v, 0f, 2f, 0.1f));
        add(DebugCommand.Slider("Hit reactions", "Reaction clip mix", () => ClipWeight, v => { ClipWeight = v; foreach (var d in Dummies()) d.Model.ReactionClipWeight = v; }, 0f, 1f, 0.05f, "How much of the meshy flinch / stagger / leg-hit clips shows on dummies (0 = jolt only)"));
        add(DebugCommand.Slider("Hit reactions", "Reaction clip speed", () => ClipSpeed, v => { ClipSpeed = v; foreach (var d in Dummies()) d.Model.ReactionClipSpeed = v; }, 0.5f, 3f, 0.1f));
        add(DebugCommand.Slider("Hit reactions", "Player camera shake", () => Player.CameraRig.ShakeScale, v => Player.CameraRig.ShakeScale = v, 0f, 2f, 0.1f));
        add(DebugCommand.Slider("Hit reactions", "Player aim kick", () => Player.AimKickScale, v => Player.AimKickScale = v, 0f, 2f, 0.1f));
        add(DebugCommand.Slider("Hit reactions", "Bullet push on bodies", () => BulletPush, v => { BulletPush = v; foreach (var d in Dummies()) if (d.Model.Ragdoll != null) d.Model.Ragdoll.BulletImpulse = v; }, 0f, 80f, 2f, "How hard the killing shot shoves a ragdoll"));
    }

    private float ClipWeight = 0.7f, ClipSpeed = 1.7f, BulletPush = 22f;
    private int _spawned;

    private void LogBodies() => DebugMenu.Instance?.Log($"Bodies: {BodyManager.Instance.Count} / {BodyManager.Settings.MaxBodies}, lifetime {BodyManager.Settings.LifetimeSeconds:0} s");

    /// <summary>Non-lethal hit on every standing dummy, from the player's side.</summary>
    private void HitDummies(HitZone zone, float amount)
    {
        foreach (var d in Dummies().Where(d => d.Health.Model.IsAlive && !d.Removed))
        {
            var height = zone is HitZone.LeftLeg or HitZone.RightLeg ? 0.5f : zone == HitZone.Head ? 1.6f : 1.3f;
            var at = d.GlobalPosition + Vector3.Up * height;
            var dir = at - (Player.GlobalPosition + Vector3.Up * 1.4f);
            dir.Y = 0;
            dir = dir.LengthSquared() > 1e-4f ? dir.Normalized() : Vector3.Forward;
            d.Health.TakeDamage(new Damage(zone, DamageType.Bullet, amount), at, dir);
        }
    }

    private void KillAll()
    {
        foreach (var d in Dummies().Where(d => !d.Health.Model.IsDead && !d.Removed))
            ShootDead(d);
    }

    /// <summary>A lethal headshot from the player's side (pushes the body away from the player).</summary>
    private void ShootDead(CombatCharacter d)
    {
        var head = d.GlobalPosition + Vector3.Up * 1.6f;
        var dir = head - (Player.GlobalPosition + Vector3.Up * 1.4f);
        dir.Y = 0;
        dir = dir.LengthSquared() > 1e-4f ? dir.Normalized() : Vector3.Forward;
        d.Health.TakeDamage(new Damage(HitZone.Head, DamageType.Bullet, 200f), head - dir * 0.1f, dir);
    }

    private void SpawnAndKill(int count)
    {
        var level = Player.GetParent();
        var forward = -Player.GlobalBasis.Z;
        forward.Y = 0;
        forward = forward.Normalized();
        var right = forward.Cross(Vector3.Up);
        var list = new List<CombatCharacter>();
        for (var i = 0; i < count; i++)
        {
            var row = i / 5;
            var col = i % 5 - 2;
            var d = new CombatCharacter { Name = $"Spawned{++_spawned}", DisplayName = $"Spawned {_spawned}" };
            d.Position = Player.GlobalPosition + forward * (4f + row * 2f) + right * col * 1.4f;
            level.AddChild(d);
            d.LookAt(Player.GlobalPosition with { Y = d.GlobalPosition.Y }, Vector3.Up); // forward (-Z) to the player
            d.ShowLabel = false; // ten overlapping status labels are unreadable
            list.Add(d);
        }
        // Give them a frame to pose, then shoot them all.
        GetTree().CreateTimer(0.2).Timeout += () => { foreach (var d in list) if (IsInstanceValid(d)) ShootDead(d); LogBodies(); };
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
            var away = owner.GlobalPosition + Vector3.Up - at;
            away = away.LengthSquared() > 1e-4f ? (away.Normalized() + Vector3.Up * 0.6f).Normalized() : Vector3.Up;
            h.TakeDamage(new Damage(HitZone.Chest, DamageType.Explosion, dmg), at, away);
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
