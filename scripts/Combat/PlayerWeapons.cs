using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Muse.Core.Combat;
using Muse.Core.Movement;
using Muse.Core.Debug;
using Muse.Core.Input;
using Muse.Debug;
using Muse.InputSystem;
using Muse.Player;

namespace Muse.Combat;

/// <summary>
/// The player's weapons (task 1.6): a carbine and a pistol. Fire / reload / switch input,
/// shots from the muzzle toward the crosshair, recoil, wall obstruction (high ready, can't
/// fire), procedural reloads, drawing and holstering, effects, rumble and the ammo HUD.
/// Rules live in <see cref="WeaponState"/>; poses and hands in <see cref="WeaponRig"/>.
/// </summary>
public partial class PlayerWeapons : Node
{
    public PlayerCharacter Player { get; set; } = null!;
    public List<WeaponState> States { get; } = new();
    public WeaponRig? Rig { get; private set; }
    public int ActiveIndex { get; private set; }
    public WeaponState? Active => ActiveIndex < States.Count ? States[ActiveIndex] : null;
    public WeaponView? ActiveView => Rig?.Active;

    /// <summary>Barrel against a wall: weapon pulled in (high ready), can't fire.</summary>
    public bool Obstructed { get; private set; }
    /// <summary>Weapon pointed at the crosshair (aiming, or for a moment after hip fire).</summary>
    public bool Pointing { get; private set; }
    /// <summary>Holster everything (treating a casualty, downed...).</summary>
    public bool Holstered { get; set; }
    public bool Switching => _switchTo >= 0;
    public int ShotsFired { get; private set; }
    public string LastResult { get; private set; } = "";
    public BulletHit LastHit { get; private set; }

    /// <summary>Seconds the weapon stays raised after a hip-fire shot.</summary>
    public float PointAfterShot { get; set; } = 0.8f;
    public bool ShowObstructionRay { get; set; }
    public bool Effects { get; set; } = true;

    public Vector3 MuzzlePosition => ActiveView is { Drawn: > 0.5f } v ? v.Muzzle.GlobalPosition : Player.GlobalPosition + Vector3.Up * 1.4f;
    public Vector3 MuzzleForward => ActiveView is { } v ? -v.Root.GlobalBasis.Z.Normalized() : -Player.GlobalBasis.Z;

    private int _switchTo = -1;
    private float _pointTimer, _queuedShot;
    private Vector3 _obstructPoint;
    private readonly RecoilModel _recoil = new();
    private readonly PhysicsRayQueryParameters3D _obstructRay = new() { CollisionMask = 1 };
    private Label _hud = null!;
    private Label _blockedMark = null!;
    /// <summary>Where a shot would land when something is in the way of the crosshair target (else null).</summary>
    public Vector3? BlockedAt { get; private set; }
    private MeshInstance3D _obstructLine = null!;
    private readonly List<IDisposable> _commands = new();
    private readonly Queue<Node3D> _holes = new();
    private StandardMaterial3D _flashMaterial = null!, _holeMaterial = null!, _tracerMaterial = null!;

    public override void _Ready()
    {
        States.Add(new WeaponState(WeaponCatalog.Carbine()));
        States.Add(new WeaponState(WeaponCatalog.Pistol()));
        // The skeleton exists once the character model has loaded.
        Callable.From(Setup).CallDeferred();

        var layer = new CanvasLayer();
        AddChild(layer);
        _hud = new Label { AnchorLeft = 1, AnchorRight = 1, AnchorTop = 1, AnchorBottom = 1, OffsetLeft = -520, OffsetTop = -200, OffsetRight = -20, OffsetBottom = -125, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, MouseFilter = Control.MouseFilterEnum.Ignore };
        _hud.AddThemeColorOverride("font_outline_color", Colors.Black);
        _hud.AddThemeConstantOverride("outline_size", 6);
        _hud.AddThemeFontSizeOverride("font_size", 26);
        layer.AddChild(_hud);
        // Blocked-shot marker: a red X where the bullet would really land (an obstacle between
        // the muzzle and the crosshair target, e.g. peeking past a corner).
        _blockedMark = new Label { Text = "✕", Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore, Size = new Vector2(40, 40), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _blockedMark.AddThemeColorOverride("font_color", new Color(1f, 0.2f, 0.15f));
        _blockedMark.AddThemeColorOverride("font_outline_color", Colors.Black);
        _blockedMark.AddThemeConstantOverride("outline_size", 5);
        _blockedMark.AddThemeFontSizeOverride("font_size", 26);
        layer.AddChild(_blockedMark);

        _flashMaterial = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.8f, 0.4f), EmissionEnabled = true, Emission = new Color(1f, 0.7f, 0.3f), EmissionEnergyMultiplier = 6f, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled };
        _holeMaterial = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.05f, 0.05f) };
        _tracerMaterial = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.9f, 0.6f, 0.6f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        _obstructLine = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.015f, 0.015f, 1f) }, TopLevel = true, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = Colors.Yellow, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, NoDepthTest = true } };
        AddChild(_obstructLine);
        RegisterDebugCommands();
    }

    private void Setup()
    {
        var skeleton = Player.Model.Skeleton;
        if (skeleton == null)
        {
            GD.PushWarning("[PlayerWeapons] no skeleton: weapons disabled");
            return;
        }
        Rig = new WeaponRig { Name = "WeaponRig", Body = Player };
        Rig.Weapons.Add(WeaponView.Load("res://assets/weapons/rifle.glb", States[0].Definition, Player.Model));
        Rig.Weapons.Add(WeaponView.Load("res://assets/weapons/pistol.glb", States[1].Definition, Player.Model));
        Rig.Weapons[0].Drawn = 1f; // start with the rifle in hand
        Rig.MagazineDropped += DropMagazine;
        skeleton.AddChild(Rig); // last modifier: runs after the animation and the other layers
    }

    public override void _ExitTree()
    {
        foreach (var c in _commands) c.Dispose();
    }

    public override void _PhysicsProcess(double delta)
    {
        var dt = (float)delta;
        if (Rig == null || Active == null)
            return;
        var menuOpen = DebugMenu.Instance?.IsOpen ?? false;
        var alive = Player.Health.Model.IsAlive;
        Holstered = !alive || Player.Treating;

        // Timers and the reload.
        foreach (var s in States)
            if (s.Update(dt) && s == Active)
            {
                InputDevices.Instance?.Rumble(0.15f, 0.25f, 0.05f);
                LastResult = "magazine in";
            }

        // Switching: holster the current weapon, then draw the next one.
        if (!menuOpen && alive && Input.IsActionJustPressed(GameActions.NextWeapon))
            SwitchTo((ActiveIndex + 1) % States.Count);
        if (!menuOpen && alive && Input.IsActionJustPressed(GameActions.Reload) && !Switching && !Holstered)
            Active.StartReload();
        UpdateDraw(dt);

        // Is the barrel against a wall? Check from the chest along where the weapon points.
        UpdateObstruction();

        // Fire.
        var aiming = Input.IsActionPressed(GameActions.Aim) && alive;
        var view = ActiveView!;
        var drawn = view.Drawn >= 0.999f;
        var held = !menuOpen && alive && Input.IsActionPressed(GameActions.Fire);
        if (held && Input.IsActionJustPressed(GameActions.Fire))
        {
            _pointTimer = PointAfterShot; // hip fire raises the weapon
            _queuedShot = 0.6f;
        }
        _queuedShot = Mathf.Max(0f, _queuedShot - dt);
        // Hold the first hip-fire shot until the character has turned toward the crosshair; a
        // quick tap made while turning is passed on (buffered) once facing, so it isn't lost.
        var facingOk = FacingAim() > Mathf.Cos(Mathf.DegToRad(35f));
        if (facingOk && _queuedShot > 0f && !held)
            Active.QueuePull();
        if (facingOk)
            _queuedShot = 0f;
        var trigger = facingOk && held;
        var gettingDownOrUp = Player.Movement.Stance is Stance.GoingProne or Stance.GettingUp;
        var result = Active.Trigger(trigger, busy: !drawn || Switching || Holstered || Player.Movement.IsSprinting || gettingDownOrUp, obstructed: Obstructed);
        switch (result)
        {
            case FireResult.Fired:
                _queuedShot = 0f;
                _pointTimer = Mathf.Max(_pointTimer, PointAfterShot);
                Shoot(aiming);
                break;
            case FireResult.Empty:
                LastResult = "click (empty)";
                InputDevices.Instance?.Rumble(0.1f, 0f, 0.03f);
                break;
            case FireResult.Obstructed:
                LastResult = "blocked: barrel against the wall";
                break;
        }
        _pointTimer = held ? Mathf.Max(_pointTimer, 0.2f) : Mathf.Max(0f, _pointTimer - dt);
        Pointing = (aiming || _pointTimer > 0f) && !Holstered;

        // Recoil settles back.
        var (rp, ry) = _recoil.Recover(Active.Definition, dt);
        if (rp != 0f || ry != 0f)
            Player.CameraRig.AddLook(ry, rp);
    }

    public override void _Process(double delta)
    {
        if (Rig == null || Active == null)
            return;
        var dt = (float)delta;
        Rig.ActiveIndex = ActiveIndex;
        Rig.AimPoint = Player.CameraRig.AimPoint(300f, 1 | HitBoxRig.HitBoxLayer, new Godot.Collections.Array<Rid>(Player.Rigs.Select(b => b.GetRid())));
        Rig.Mode = Obstructed ? CarryMode.High
            : Pointing ? CarryMode.Aim
            : Player.Movement.IsSprinting ? CarryMode.Sprint
            : CarryMode.Ready;
        Rig.Reload = Active.Reloading ? Active.ReloadProgress : -1f;
        Rig.Prone = Player.ProneAmount;
        Rig.Crawling = Player.Movement.Stance == Stance.Prone && Player.Movement.Speed > 0.12f;
        Rig.ReloadFromEmpty = Active.ReloadFromEmpty;
        Rig.Kick = Mathf.MoveToward(Rig.Kick, 0f, dt * 9f);

        // Blocked-shot marker (only while the weapon is up and could fire).
        BlockedAt = null;
        // Shows wherever the crosshair target can't be hit: the barrel against the wall
        // (weapon pulled in, can't fire) or the shot's path from the muzzle cut by a corner.
        if (ActiveView is { Drawn: > 0.99f } && (Pointing || Input.IsActionPressed(GameActions.Aim)))
        {
            if (Obstructed)
                BlockedAt = _obstructPoint;
            else
            {
                var (_, end, blocked, _) = Player.ShotPath(1 | HitBoxRig.HitBoxLayer);
                if (blocked)
                    BlockedAt = end;
            }
        }
        var cam = Player.CameraRig.Camera;
        _blockedMark.Visible = BlockedAt is { } at && !cam.IsPositionBehind(at);
        if (_blockedMark.Visible)
            _blockedMark.Position = cam.UnprojectPosition(BlockedAt!.Value) - _blockedMark.Size / 2f;

        var a = Active;
        var state = Switching ? "switching" : a.Reloading ? "RELOADING" : Obstructed ? "BLOCKED" : a.IsEmpty ? "EMPTY" : "";
        _hud.Text = $"{a.Definition.Name}  {a.Magazine} / {(a.InfiniteAmmo ? "∞" : a.Reserve.ToString())}" +
                    (a.Definition.Class == WeaponClass.Rifle ? $"  [{(a.Definition.FireMode == FireMode.Auto ? "AUTO" : "SEMI")}]" : "") +
                    (state.Length > 0 ? $"\n{state}" : "");
    }

    /// <summary>One shot from the muzzle toward the crosshair (same path as the aim laser), with spread.</summary>
    private void Shoot(bool aiming)
    {
        var a = Active!;
        var (from, to, _, _) = Player.ShotPath(1 | HitBoxRig.HitBoxLayer);
        var moving = Mathf.Clamp(Player.Movement.Speed / Mathf.Max(Player.Movement.Settings.RunSpeed, 0.1f), 0f, 1f);
        var dir = Ballistics.Spread(to - from, a.Spread(aiming, moving) - a.Definition.BloomPerShot); // bloom counts from the next shot
        var hit = Ballistics.Fire(Player.GetWorld3D(), from, dir, a.Definition.Range, a.Definition.Damage, Player.Rigs.Select(b => b.GetRid()));
        ShotsFired++;
        LastHit = hit;
        LastResult = hit.Description;

        var (kp, ky) = _recoil.Kick(a.Definition, GD.Randf());
        Player.CameraRig.AddLook(ky, aiming ? kp : kp * 0.8f);
        Rig!.Kick = 1f;
        var rifle = a.Definition.Class == WeaponClass.Rifle;
        InputDevices.Instance?.Rumble(rifle ? 0.35f : 0.2f, rifle ? 0.45f : 0.7f, rifle ? 0.06f : 0.08f);
        if (Effects)
            SpawnEffects(from, hit);
    }

    private float FacingAim()
    {
        var f = -Player.GlobalBasis.Z; f.Y = 0;
        var c = Player.CameraRig.FlatForward;
        return f.Normalized().Dot(c.Normalized());
    }

    private void UpdateObstruction()
    {
        var view = ActiveView;
        if (view == null || Rig == null || view.Drawn < 0.5f)
        {
            Obstructed = false;
            _obstructLine.Visible = false;
            return;
        }
        // From the chest toward the crosshair (when pointing) or straight ahead; the weapon
        // reaches about this far in front of the chest when raised.
        var from = Rig.RightShoulderWorld == Vector3.Zero ? Player.GlobalPosition + Vector3.Up * 1.45f : Rig.RightShoulderWorld;
        var dir = Pointing ? (Rig.AimPoint - from).Normalized() : Player.CameraRig.FlatForward;
        if (!Pointing)
            dir = -Player.GlobalBasis.Z;
        var reach = WeaponRig.AimReach(view); // muzzle distance from the shoulder in the aim pose, plus a margin
        _obstructRay.From = from;
        _obstructRay.To = from + dir * (reach + (Obstructed ? 0.06f : 0f)); // a little hysteresis
        _obstructRay.Exclude = new Godot.Collections.Array<Rid> { Player.GetRid() };
        var hit = Player.GetWorld3D().DirectSpaceState.IntersectRay(_obstructRay);
        Obstructed = hit.Count > 0;
        if (Obstructed)
            _obstructPoint = (Vector3)hit["position"];
        if (_obstructLine.Visible = ShowObstructionRay)
        {
            var end = Obstructed ? (Vector3)hit["position"] : _obstructRay.To;
            var basis = Basis.LookingAt(end - from, Mathf.Abs(dir.Y) > 0.99f ? Vector3.Right : Vector3.Up);
            basis.Z *= Mathf.Max(from.DistanceTo(end), 0.01f);
            _obstructLine.GlobalTransform = new Transform3D(basis, (from + end) / 2f);
            ((StandardMaterial3D)_obstructLine.MaterialOverride).AlbedoColor = Obstructed ? Colors.Red : Colors.Yellow;
        }
    }

    public void SwitchTo(int index)
    {
        if (index == ActiveIndex && !Switching || index < 0 || index >= States.Count)
            return;
        Active?.CancelReload();
        _switchTo = index;
    }

    private void UpdateDraw(float dt)
    {
        if (Rig == null) return;
        var view = Rig.Weapons[ActiveIndex];
        var def = States[ActiveIndex].Definition;
        if (Switching || Holstered)
        {
            if (Holstered) Active?.CancelReload();
            view.Drawn = Mathf.MoveToward(view.Drawn, 0f, dt / def.HolsterSeconds);
            if (view.Drawn <= 0f && Switching)
            {
                ActiveIndex = _switchTo;
                _switchTo = -1;
                _recoil.Reset();
            }
        }
        else
        {
            view.Drawn = Mathf.MoveToward(view.Drawn, 1f, dt / def.DrawSeconds);
        }
        // Every other weapon stays holstered.
        for (var i = 0; i < Rig.Weapons.Count; i++)
            if (i != ActiveIndex) Rig.Weapons[i].Drawn = 0f;
    }

    // ------------------------------------------------------------ effects

    private void SpawnEffects(Vector3 from, BulletHit hit)
    {
        var root = GetTree().CurrentScene ?? (Node)GetTree().Root;
        // Muzzle flash: a bright billboard and a light, for two frames.
        var flash = new MeshInstance3D { Mesh = new QuadMesh { Size = Vector2.One * 0.16f }, MaterialOverride = _flashMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        var light = new OmniLight3D { LightColor = new Color(1f, 0.75f, 0.4f), LightEnergy = 3f, OmniRange = 4f };
        flash.AddChild(light);
        root.AddChild(flash);
        flash.GlobalPosition = from + MuzzleForward * 0.05f;
        GetTree().CreateTimer(0.04).Timeout += flash.QueueFree;

        // Tracer.
        var length = from.DistanceTo(hit.Position);
        if (length > 1f)
        {
            var tracer = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.012f, 0.012f, 1f) }, MaterialOverride = _tracerMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            root.AddChild(tracer);
            var basis = Basis.LookingAt(hit.Position - from, Mathf.Abs((hit.Position - from).Normalized().Y) > 0.99f ? Vector3.Right : Vector3.Up);
            basis.Z *= length;
            tracer.GlobalTransform = new Transform3D(basis, (from + hit.Position) / 2f);
            GetTree().CreateTimer(0.05).Timeout += tracer.QueueFree;
        }
        if (!hit.Any)
            return;

        // Impact puff, plus a bullet hole on walls (the oldest are recycled).
        var puff = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.04f, Height = 0.08f }, MaterialOverride = hit.Box != null ? new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.05f, 0.05f) } : new StandardMaterial3D { AlbedoColor = new Color(0.75f, 0.72f, 0.65f) }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        root.AddChild(puff);
        puff.GlobalPosition = hit.Position;
        var tween = puff.CreateTween();
        tween.TweenProperty(puff, "scale", Vector3.One * 2.5f, 0.15);
        tween.TweenCallback(Callable.From(puff.QueueFree));
        if (hit.Box == null)
        {
            var hole = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.018f, BottomRadius = 0.018f, Height = 0.004f }, MaterialOverride = _holeMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            root.AddChild(hole);
            var n = hit.Normal.Normalized();
            var side = n.Cross(Mathf.Abs(n.Y) < 0.99f ? Vector3.Up : Vector3.Right).Normalized();
            hole.GlobalTransform = new Transform3D(new Basis(side, n, side.Cross(n)), hit.Position + n * 0.002f);
            _holes.Enqueue(hole);
            if (_holes.Count > 80) _holes.Dequeue().QueueFree();
        }
    }

    private void DropMagazine(WeaponView view, Transform3D at)
    {
        if (view.Magazine is not MeshInstance3D mesh || !Effects)
            return;
        var body = new RigidBody3D { CollisionLayer = 8, CollisionMask = 1, Mass = 0.4f };
        var copy = (MeshInstance3D)mesh.Duplicate();
        copy.Transform = Transform3D.Identity;
        body.AddChild(copy);
        // Collision box around the magazine mesh (its bounds include the weapon offset).
        var aabb = mesh.GetAabb();
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = aabb.Size }, Position = aabb.GetCenter() });
        (GetTree().CurrentScene ?? GetTree().Root).AddChild(body);
        body.GlobalTransform = at;
        body.LinearVelocity = Player.Velocity * 0.8f + Vector3.Down * 0.5f;
        GetTree().CreateTimer(12).Timeout += body.QueueFree;
    }

    // ------------------------------------------------------------ debug

    private void RegisterDebugCommands()
    {
        var r = DebugCommands.Registry;
        void Add(DebugCommand c) => _commands.Add(r.Register(c));
        var rifle = States[0];
        var pistol = States[1];
        Add(DebugCommand.Action("Weapons", "Equip rifle", () => SwitchTo(0)));
        Add(DebugCommand.Action("Weapons", "Equip pistol", () => SwitchTo(1)));
        Add(DebugCommand.Toggle("Weapons", "Infinite ammo", () => rifle.InfiniteAmmo, v => { foreach (var s in States) s.InfiniteAmmo = v; }, "Reloads never use up spare ammo"));
        Add(DebugCommand.Action("Weapons", "Refill all ammo", () => { foreach (var s in States) { s.CancelReload(); s.Magazine = s.Definition.MagazineSize; s.Reserve = s.Definition.StartingReserve; } }));
        Add(DebugCommand.Action("Weapons", "Empty magazine", () => { if (Active != null) Active.Magazine = 0; }, "To test the empty reload (bolt release / slide)"));
        Add(DebugCommand.Action("Weapons", "Leave 3 rounds", () => { if (Active != null) Active.Magazine = Math.Min(Active.Magazine, 3); }));
        Add(DebugCommand.Toggle("Weapons", "Rifle full auto", () => rifle.Definition.FireMode == FireMode.Auto, v => rifle.Definition.FireMode = v ? FireMode.Auto : FireMode.Semi));
        Add(DebugCommand.Slider("Weapons", "Rifle damage", () => rifle.Definition.Damage, v => rifle.Definition.Damage = v, 5f, 120f, 1f));
        Add(DebugCommand.Slider("Weapons", "Pistol damage", () => pistol.Definition.Damage, v => pistol.Definition.Damage = v, 5f, 120f, 1f));
        Add(DebugCommand.Slider("Weapons", "Rifle rounds per minute", () => rifle.Definition.RoundsPerMinute, v => rifle.Definition.RoundsPerMinute = v, 300f, 1200f, 25f));
        Add(DebugCommand.Slider("Weapons", "Rifle recoil", () => rifle.Definition.RecoilPitch, v => rifle.Definition.RecoilPitch = v, 0f, 4f, 0.1f, "Camera kick per shot (degrees up)"));
        Add(DebugCommand.Slider("Weapons", "Pistol recoil", () => pistol.Definition.RecoilPitch, v => pistol.Definition.RecoilPitch = v, 0f, 6f, 0.1f));
        Add(DebugCommand.Slider("Weapons", "Recoil settle-back", () => rifle.Definition.RecoilRecovery, v => { foreach (var s in States) s.Definition.RecoilRecovery = v; }, 0f, 1f, 0.05f, "Share of the kick that settles back on its own (0 = you pull it all down)"));
        Add(DebugCommand.Slider("Weapons", "Rifle reload seconds", () => rifle.Definition.ReloadSeconds, v => { rifle.Definition.ReloadSeconds = v; rifle.Definition.EmptyReloadSeconds = v + 0.5f; }, 0.8f, 5f, 0.1f));
        Add(DebugCommand.Slider("Weapons", "Pistol reload seconds", () => pistol.Definition.ReloadSeconds, v => { pistol.Definition.ReloadSeconds = v; pistol.Definition.EmptyReloadSeconds = v + 0.3f; }, 0.6f, 4f, 0.1f));
        Add(DebugCommand.Slider("Weapons", "Hip spread (rifle)", () => rifle.Definition.HipSpread, v => rifle.Definition.HipSpread = v, 0f, 8f, 0.25f, "Random cone (degrees) when firing without aiming"));
        Add(DebugCommand.Toggle("Weapons", "Show obstruction check", () => ShowObstructionRay, v => ShowObstructionRay = v, "Yellow line = room for the weapon, red = against a wall (weapon pulled in, can't fire)"));
        Add(DebugCommand.Toggle("Weapons", "Shot effects", () => Effects, v => Effects = v, "Muzzle flash, tracer, impacts, dropped magazines"));
        Add(DebugCommand.Toggle("Weapons", "Hands on weapon (IK)", () => Rig?.HandIK ?? false, v => { if (Rig != null) Rig.HandIK = v; }, "Off = arms play the clip (to compare)"));
        Add(DebugCommand.Slider("Weapons", "Hand offset from weapon", () => Rig?.HandOutset ?? 0f, v => { if (Rig != null) Rig.HandOutset = v; }, -0.05f, 0.1f, 0.005f));
        Add(DebugCommand.Slider("Weapons", "Palm length", () => Rig?.PalmLength ?? 0f, v => { if (Rig != null) Rig.PalmLength = v; }, 0f, 0.15f, 0.005f, "Wrist-to-grip distance"));
        Add(DebugCommand.Slider("Weapons", "Spine follows aim", () => Rig?.SpinePitchShare ?? 0f, v => { if (Rig != null) Rig.SpinePitchShare = v; }, 0f, 1f, 0.05f, "Share of looking up/down done by the upper body"));
    }
}
