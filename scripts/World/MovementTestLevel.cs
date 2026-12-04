using System.Linq;
using Godot;
using Muse.Core.Input;
using Muse.InputSystem;
using Muse.Player;

namespace Muse.World;

/// <summary>
/// Grey-box test range for movement and camera: open ground, cover-height
/// blocks, walls, a low tunnel (crouch / standing-room check), ramps and
/// stairs. Built in code so it's easy to change.
/// </summary>
public partial class MovementTestLevel : Node3D
{
    private static readonly Color Ground = new(0.42f, 0.43f, 0.45f);
    private static readonly Color Block = new(0.62f, 0.62f, 0.6f);
    private static readonly Color Accent = new(0.85f, 0.55f, 0.2f);

    public override void _Ready()
    {
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial() },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = 0.55f,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapExposure = 0.85f,
            SsaoEnabled = true,
        };
        AddChild(new WorldEnvironment { Environment = env });
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-50, -35, 0),
            ShadowEnabled = true,
            LightEnergy = 0.9f,
            // Tight shadows so feet visibly touch the ground: low bias (no gap between a
            // foot and its shadow) and a shorter range for sharper, higher-resolution shadows.
            ShadowBias = 0.04f,
            ShadowNormalBias = 1.0f,
            DirectionalShadowMaxDistance = 40f,
            ShadowBlur = 0.5f,
        });

        Box(new Vector3(0, -0.5f, 0), new Vector3(120, 1, 120), Ground, grid: true);

        // Cover-height blocks (~1.1 m) and full-height walls (3 m).
        for (var i = 0; i < 5; i++)
            Box(new Vector3(-8 + i * 4, 0.55f, -8), new Vector3(2, 1.1f, 0.6f), Block);
        Box(new Vector3(-12, 1.5f, -16), new Vector3(10, 3, 0.6f), Block);
        Box(new Vector3(6, 1.5f, -14), new Vector3(0.6f, 3, 8), Block);

        // Low tunnel: 1.3 m ceiling (standing needs 1.8 m), forces crouch/slide.
        Box(new Vector3(14, 1.3f + 0.15f, 0), new Vector3(3, 0.3f, 10), Accent);
        Box(new Vector3(12.35f, 0.65f, 0), new Vector3(0.3f, 1.3f, 10), Block);
        Box(new Vector3(15.65f, 0.65f, 0), new Vector3(0.3f, 1.3f, 10), Block);

        // Ramp and stairs.
        var ramp = Box(new Vector3(-14, 1f, 6), new Vector3(4, 0.3f, 10), Block);
        ramp.RotationDegrees = new Vector3(15, 0, 0);
        for (var i = 0; i < 8; i++)
        {
            var h = (i + 1) * 0.2f;
            Box(new Vector3(-6, h / 2f, 4 + i * 0.35f), new Vector3(3, h, 0.35f), Block);
        }
        Box(new Vector3(-6, 0.8f, 7.8f), new Vector3(3, 1.6f, 2), Block);

        // High-ceiling hall (4 m) with a 2.2 m doorway and a 1.82 m beam inside (just above the
        // 1.8 m collision capsule, so you can walk under it upright; the head ducks if it bobs up).
        const float hx = -34f, hz = 0f, half = 6f, wallH = 4f, t = 0.4f;
        Box(new Vector3(hx, wallH / 2, hz - half), new Vector3(half * 2, wallH, t), Block);          // north wall
        Box(new Vector3(hx, wallH / 2, hz + half), new Vector3(half * 2, wallH, t), Block);          // south wall
        Box(new Vector3(hx - half, wallH / 2, hz), new Vector3(t, wallH, half * 2), Block);          // west wall
        // East wall with a 2.4 m wide, 2.2 m high doorway at z = 0.
        Box(new Vector3(hx + half, wallH / 2, hz - 3.6f), new Vector3(t, wallH, 4.8f), Block);
        Box(new Vector3(hx + half, wallH / 2, hz + 3.6f), new Vector3(t, wallH, 4.8f), Block);
        Box(new Vector3(hx + half, 2.2f + (wallH - 2.2f) / 2, hz), new Vector3(t, wallH - 2.2f, 2.4f), Block);
        Box(new Vector3(hx, wallH + 0.15f, hz), new Vector3(half * 2 + t, 0.3f, half * 2 + t), Block); // roof
        Box(new Vector3(hx - 2f, 1.82f + 0.1f, hz), new Vector3(0.3f, 0.2f, half * 2 - 0.5f), Accent); // low beam

        // Long sprint lane markers.
        for (var z = -40; z <= 40; z += 10)
            Box(new Vector3(30, 0.05f, z), new Vector3(0.3f, 0.1f, 0.3f), Accent);

        _player = new PlayerCharacter { Name = "Player", Position = new Vector3(0, 0.1f, 4) };
        AddChild(_player);

        // Firing range: three dummies facing the player's start, behind the cover blocks.
        for (var i = 0; i < 3; i++)
        {
            var dummy = new Muse.Combat.CombatCharacter { Name = $"Dummy{i + 1}", DisplayName = $"Dummy {i + 1}", Position = new Vector3(-4 + i * 4, 0, -22), RotationDegrees = new Vector3(0, 180, 0) };
            AddChild(dummy);
        }
        _combat = new Muse.Combat.CombatDebug { Name = "Combat", Player = _player };
        AddChild(_combat);

        _levelCommands.Add(Muse.Debug.DebugCommands.Registry.Register(Muse.Core.Debug.DebugCommand.Action("Level", "Teleport: facing a wall (weapon test)", TeleportFacingWall,
            "Right up against the long wall: the weapon should pull in (high ready) and refuse to fire")));
        BuildHud();
        _selfTest = OS.GetCmdlineUserArgs().Contains("--self-test");

        // Level debug commands: jump straight to each test area.
        var reg = Muse.Debug.DebugCommands.Registry;
        foreach (var (label, at) in new[]
                 {
                     ("Teleport: tunnel entrance", new Vector3(14, 0.05f, 6.5f)),
                     ("Teleport: inside tunnel", new Vector3(14, 0.05f, 0f)),
                     ("Teleport: stairs", new Vector3(-6, 0.05f, 2.4f)),
                     ("Teleport: long wall", new Vector3(-12, 0.05f, -17.2f)),
                     ("Teleport: cover blocks", new Vector3(0, 0.05f, -6f)),
                     ("Teleport: firing range (dummies)", new Vector3(0, 0.05f, -15f)),
                     ("Teleport: high-ceiling hall", new Vector3(-30f, 0.05f, 0f)),
                     ("Teleport: hall doorway", new Vector3(-25f, 0.05f, 0f)),
                 })
        {
            _levelCommands.Add(reg.Register(Muse.Core.Debug.DebugCommand.Action("Level", label, () =>
            {
                Teleport(at);
                // Inside the tunnel there's no room to stand: arrive crouched.
                if (at.Z > -5f && at.Z < 5f && at.X > 12f && at.X < 16f && _player.Movement.Stance == Muse.Core.Movement.Stance.Standing)
                {
                    Input.ActionPress(GameActions.Crouch);
                    GetTree().CreateTimer(0.1).Timeout += () => Input.ActionRelease(GameActions.Crouch);
                }
            })));
        }
    }

    private readonly System.Collections.Generic.List<System.IDisposable> _levelCommands = new();

    /// <summary>Right up against the long wall, facing it (weapon obstruction / high ready).</summary>
    private void TeleportFacingWall()
    {
        Teleport(new Vector3(-12f, 0.05f, -15.25f));
        _player.CameraRig.AddLook(-_player.CameraRig.Yaw, -_player.CameraRig.Pitch);
    }

    public override void _ExitTree()
    {
        foreach (var c in _levelCommands)
            c.Dispose();
    }

    // ---- Automated movement checks (CI): "-- --self-test" ----
    // Drives the real input actions and checks the character responds.
    // Prints SELFTEST PASS/FAIL and quits with exit code 0/1.
    private PlayerCharacter _player = null!;
    private Muse.Combat.CombatDebug _combat = null!;
    private bool _selfTest;
    private float _t;
    private int _step;
    private float _maxY;
    private readonly System.Collections.Generic.List<string> _failures = new();

    private void Teleport(Vector3 position)
    {
        _player.GlobalPosition = position;
        _player.Velocity = Vector3.Zero;
        _player.Movement.SyncVelocity(System.Numerics.Vector2.Zero);
        _player.ResetPhysicsInterpolation();
    }

    private void ReleaseAll()
    {
        foreach (var a in new[] { GameActions.MoveForward, GameActions.MoveBack, GameActions.Sprint, GameActions.Crouch })
            Input.ActionRelease(a);
    }

    private void Next() { _step++; _t = 0; }

    private System.Collections.Generic.List<Muse.Combat.CombatCharacter> Dummies() =>
        GetChildren().OfType<Muse.Combat.CombatCharacter>().OrderBy(d => d.Name.ToString()).ToList();
    private Muse.Combat.CombatCharacter Dummy(int i) => Dummies()[i];

    private float _stallTime, _worstStall;
    private readonly System.Collections.Generic.List<float> _footSlide = new();
    private Vector3 _lastL, _lastR;
    private string _slideAction = "";

    private void StartSlideCheck(string action)
    {
        ReleaseAll();
        Input.ActionRelease(GameActions.MoveLeft);
        Input.ActionRelease(GameActions.MoveRight);
        Teleport(new Vector3(25, 0.05f, 25));
        Input.ActionPress(GameActions.Aim);
        Input.ActionPress(action);
        _slideAction = action;
        _footSlide.Clear();
        _lastL = _lastR = Vector3.Inf;
        _step++; _t = 0;
    }

    /// <summary>Median horizontal speed of the lower foot (should be ~0 when it's planted).</summary>
    private bool SlideCheck(string name)
    {
        var sk = _player.Model.Skeleton;
        if (sk != null && _t > 1.0f)
        {
            // Each foot on the ground (within 3 cm) should stay put; take the slower one
            // (the one actually bearing weight) each frame.
            var dt = (float)GetPhysicsProcessDeltaTime();
            var toes = _player.Model.Grounding!.ToeWorld;
            var l = toes[0];
            var rgt = toes[1];
            var groundY = _player.GlobalPosition.Y;
            var best = float.MaxValue;
            if (_lastL != Vector3.Inf && l.Y - groundY < 0.07f)
                best = Mathf.Min(best, new Vector2(l.X - _lastL.X, l.Z - _lastL.Z).Length() / dt);
            if (_lastR != Vector3.Inf && rgt.Y - groundY < 0.07f)
                best = Mathf.Min(best, new Vector2(rgt.X - _lastR.X, rgt.Z - _lastR.Z).Length() / dt);
            if (best < float.MaxValue)
                _footSlide.Add(best);
            _lastL = l;
            _lastR = rgt;
        }
        if (_t < 3.0f)
            return false;
        _footSlide.Sort();
        var median = _footSlide.Count > 0 ? _footSlide[_footSlide.Count / 2] : 99f;
        var speed = _player.Movement.Speed;
        // Backpedal must be clean; strafes are placeholders (meshy clips) - only guard against
        // the full moonwalk (planted foot sliding at the movement speed) coming back.
        var limit = name.StartsWith("strafe") ? 0.85f : 0.45f;
        Check(median < speed * limit, $"{name}: planted foot slides {median:0.00} m/s while moving {speed:0.00} m/s (limit {speed * limit:0.00})");
        Input.ActionRelease(_slideAction);
        return true;
    }
    private float _camJitter;
    private float _lastBack, _lastBackDelta;
    private int _reversals;
    private int _clipFrames;
    private float _maxHead;
    private int _shotsBefore, _ammoBefore;
    private float _gapMin, _gapMax;
    private float _footWorst;
    private int _contactFrames, _sprintFrames;
    private int _footSamples;

    private void Sample()
    {
        if (_player.Model.Grounding is not { Active: true } g) return;
        _gapMin = Mathf.Min(_gapMin, g.Gap);
        _gapMax = Mathf.Max(_gapMax, g.Gap);
    }

    /// <summary>Top of the head as drawn (after the procedural duck, when it's on).</summary>
    private float HeadTop()
    {
        if (_player.Model.Duck is { Active: true } duck)
            return duck.HeadTopY;
        var sk = _player.Model.Skeleton;
        if (sk == null) return 0;
        var bone = sk.FindBone("head_end");
        return bone < 0 ? 0 : (sk.GlobalTransform * sk.GetBoneGlobalPose(bone).Origin).Y;
    }
    private readonly PhysicsShapeQueryParameters3D _clearanceQuery = new() { Shape = new SphereShape3D { Radius = 0.1f }, CollisionMask = 1 };
    private Vector3 _lastCam;
    private Vector3 _lastPos;

    private void StartStairRun(Vector3 from, string action, float strength, string? extra)
    {
        ReleaseAll();
        Input.ActionRelease(GameActions.MoveRight);
        Teleport(from);
        Input.ActionPress(action, strength);
        if (extra != null)
            Input.ActionPress(extra, 0.5f);
        _stallTime = _worstStall = 0;
        _maxY = 0;
        _lastPos = from;
        _step++;
        _t = 0;
    }

    /// <summary>Returns true when the run is over (and records the result).</summary>
    private bool StairRun(string name, bool climbing)
    {
        var dt = (float)GetPhysicsProcessDeltaTime();
        var pos = _player.GlobalPosition;
        var flatSpeed = new Vector2(pos.X - _lastPos.X, pos.Z - _lastPos.Z).Length() / dt;
        _lastPos = pos;
        _maxY = Mathf.Max(_maxY, pos.Y);
        var onStairs = pos.Z > 3.3f && pos.Z < 6.7f;
        if (_t > 0.4f && onStairs && flatSpeed < 0.3f)
            _stallTime += dt;
        else
            _stallTime = 0;
        _worstStall = Mathf.Max(_worstStall, _stallTime);

        var done = climbing ? (pos.Z > 6.9f || _t > 15f) : (pos.Z < 3.0f || _t > 15f);
        if (!done)
            return false;
        var reached = climbing ? _maxY > 1.5f : pos.Y < 0.2f;
        Check(reached && _worstStall < 0.15f, $"{name}: reached={reached} worst stall {_worstStall:0.00}s");
        ReleaseAll();
        Input.ActionRelease(GameActions.MoveRight);
        return true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_selfTest)
            return;
        _t += (float)delta;
        var m = _player.Movement;
        var pos = _player.GlobalPosition;
        switch (_step)
        {
            // Feet on the ground: idle, then sprinting.
            case 0:
                _gapMin = float.MaxValue; _gapMax = float.MinValue;
                _step = 40; _t = 0;
                break;
            case 40:
                if (_t > 1.0f) Sample();
                if (_t < 2.2f) break;
                Check(_gapMax < 0.015f && _gapMin > -0.015f, $"idle: feet on the ground (gap {_gapMin * 100:0.0}..{_gapMax * 100:0.0} cm)");
                Teleport(new Vector3(25, 0.05f, 40)); // open ground, clear of the lane markers
                _contactFrames = _sprintFrames = 0;
                Input.ActionPress(GameActions.MoveForward);
                Input.ActionPress(GameActions.Sprint);
                _gapMin = float.MaxValue; _gapMax = float.MinValue;
                _step = 41; _t = 0;
                break;
            case 41:
                if (_t > 1.5f) Sample();
                if (_t > 1.5f && _player.Model.Grounding is { } gg)
                {
                    _contactFrames += Mathf.Min(Mathf.Abs(gg.FootGap[0]), Mathf.Abs(gg.FootGap[1])) < 0.015f ? 1 : 0;
                    _sprintFrames++;
                }
                if (_t < 3.0f) break;
                // Running has airborne moments, so only the lowest point must touch.
                Check(Mathf.Abs(_gapMin) < 0.02f, $"sprint: feet reach the ground (lowest gap {_gapMin * 100:0.0} cm)");
                var contact = _sprintFrames > 0 ? (float)_contactFrames / _sprintFrames : 0f;
                // The meshy sprint clip barely touches down (7% without foot locking).
                Check(contact > 0.12f, $"sprint: a foot is on the ground for {contact * 100:0}% of the stride");
                ReleaseAll();
                Teleport(new Vector3(0, 0.05f, 4));
                _step = 42; _t = 0;
                break;
            case 42 when _t > 0.5f:
                _step = 50; _t = 0;
                break;

            // Moonwalk check: while aiming, the lower (planted) foot should barely slide.
            case 50:
                StartSlideCheck(GameActions.MoveLeft);
                break;
            case 51:
                if (SlideCheck("strafe left")) StartSlideCheck(GameActions.MoveRight);
                break;
            case 52:
                if (SlideCheck("strafe right")) StartSlideCheck(GameActions.MoveBack);
                break;
            case 53:
                if (SlideCheck("backpedal")) { ReleaseAll(); Input.ActionRelease(GameActions.Aim); _step = 54; _t = 0; }
                break;
            case 54 when _t > 0.5f:
                _step = 60; _t = 0;
                break;

            // Health & damage: universal death rules on the firing-range dummies.
            case 60:
                foreach (var d in Dummies()) d.Reset();
                Teleport(new Vector3(0, 0.05f, -14));
                _step = 61; _t = 0;
                break;
            case 61 when _t > 0.5f:
                {
                    var d = Dummy(1);
                    var head = d.HitBoxes.Boxes.First(b => b.Zone == Muse.Core.Combat.HitZone.Head).GlobalPosition;
                    _combat.ShootRay(head + Vector3.Back * 4f, head);
                    Check(d.Health.Model.IsDead, $"headshot kills instantly ({d.Health.Model.State}, {d.Health.Model.CauseOfDeath})");
                    var a = Dummy(0);
                    var chest = a.HitBoxes.Boxes.First(b => b.Zone == Muse.Core.Combat.HitZone.Abdomen).GlobalPosition;
                    for (var i = 0; i < 4; i++) _combat.ShootRay(chest + Vector3.Back * 4f, chest);
                    Check(a.Health.Model.State == Muse.Core.Combat.VitalState.Downed, $"body shots bring a dummy down, not dead ({a.Health.Model.State})");
                    Teleport(a.GlobalPosition + Vector3.Back * 1.0f);
                    Input.ActionPress(GameActions.Interact);
                    _step = 62; _t = 0;
                }
                break;
            case 62 when _t > Dummy(0).Health.Model.Settings.StabiliseSeconds + 0.5f:
                Input.ActionRelease(GameActions.Interact);
                Check(Dummy(0).Health.Model.State == Muse.Core.Combat.VitalState.Stabilised, $"holding Interact stabilises a downed dummy ({Dummy(0).Health.Model.State})");
                {
                    var c = Dummy(2);
                    var mid = Dummy(1);
                    mid.Reset();
                    var hpBefore = mid.Health.Model.Health;
                    _combat.Explode(c.GlobalPosition + Vector3.Up * 0.5f, 100f, 8f);
                    Check(c.Health.Model.IsDead, $"close explosion kills instantly ({c.Health.Model.State})");
                    Check(mid.Health.Model.IsAlive && mid.Health.Model.Health < hpBefore, $"4 m from the blast: hurt but alive ({mid.Health.Model.State}, health {mid.Health.Model.Health:0})");
                    Check(Dummy(0).Health.Model.State != Muse.Core.Combat.VitalState.Dead, $"8 m from the blast: survives ({Dummy(0).Health.Model.State})");
                    Dummy(1).Reset(); // stand back up before the heart shot (bones update next frame)
                }
                _step = 63; _t = 0;
                break;
            case 63 when _t > 0.3f:
                {
                    var d = Dummy(1);
                    var heart = d.HitBoxes.HeartPosition;
                    _combat.ShootRay(heart + d.GlobalBasis.Z * 4f, heart);
                    Check(d.Health.Model.IsDead && (d.Health.Model.CauseOfDeath ?? "").Contains("heart"), $"heart shot kills instantly ({d.Health.Model.CauseOfDeath}; hit: {_combat.LastHit})");
                    // Lung: survives the hit but bleeds.
                    var a = Dummy(0);
                    a.Reset();
                    var lung = a.HitBoxes.OrganPosition(Muse.Core.Combat.Organ.LungRight);
                    _combat.ShootRay(lung + a.GlobalBasis.Z * 4f, lung);
                    Check(a.Health.Model.IsAlive && a.Health.Model.BleedPerSecond >= 3f, $"lung shot: alive but bleeding ({_combat.LastHit})");
                }
                foreach (var d in Dummies()) d.Reset();
                Teleport(new Vector3(-0.6f, 0.05f, -16.5f)); // in front of the middle dummy (offset for the right-shoulder camera)
                _step = 64; _t = 0;
                break;
            case 64 when _t > 0.6f:
                {
                    // Scripted shot along the laser hits exactly what the laser points at.
                    var (_, end, _, hit) = _player.ShotPath(1 | Muse.Combat.HitBoxRig.HitBoxLayer);
                    var target = hit.Count > 0 ? hit["collider"].As<GodotObject>() as Muse.Combat.HitBox : null;
                    _combat.Shoot();
                    var ok = target != null ? _combat.LastHit.StartsWith(target.Health.DisplayName) : !_combat.LastHit.Contains("Dummy");
                    Check(ok, $"shots hit where the laser points (laser on {(target != null ? target.Health.DisplayName + " " + target.Zone : "nothing")} at {end.Snapped(Vector3.One * 0.01f)}; hit: {_combat.LastHit})");
                }
                foreach (var d in Dummies()) d.Reset();
                Input.ActionPress(GameActions.Aim);
                _step = 65; _t = 0;
                break;
            case 65 when _t > 0.8f:
                {
                    // Weapons (1.6): the rifle is in the hands, shots start at its muzzle.
                    var w = _player.Weapons!;
                    var muzzle = w.MuzzlePosition;
                    var wrist = w.Rig!.RightWristWorld;
                    Check(w.ActiveView!.Drawn >= 0.99f && w.Active!.Definition.Name == "Carbine", $"starts with the rifle drawn ({w.Active!.Definition.Name}, drawn {w.ActiveView.Drawn:0.00})");
                    Check(wrist.DistanceTo(w.ActiveView.GripR.GlobalPosition) < 0.15f, $"right hand on the grip ({wrist.DistanceTo(w.ActiveView.GripR.GlobalPosition) * 100:0} cm)");
                    Check(_player.ShotPath(1).From.DistanceTo(muzzle) < 0.01f && muzzle.Y > 1.2f, $"shots start at the muzzle ({muzzle.Snapped(Vector3.One * 0.01f)})");
                    _shotsBefore = w.ShotsFired;
                    _ammoBefore = w.Active!.Magazine;
                    Input.ActionPress(GameActions.Fire);
                }
                _step = 66; _t = 0;
                break;
            case 66 when _t > 0.5f:
                {
                    Input.ActionRelease(GameActions.Fire);
                    var w = _player.Weapons!;
                    var shots = w.ShotsFired - _shotsBefore;
                    Check(shots >= 5 && shots <= 8, $"rifle is full auto: 0.5 s of trigger fired {shots} shots");
                    Check(w.Active!.Magazine == _ammoBefore - shots, $"each shot uses a round ({_ammoBefore} -> {w.Active.Magazine})");
                    Check(w.LastHit.Box != null, $"rifle hits the dummy in front ({w.LastResult})");
                    Input.ActionPress(GameActions.Reload);
                }
                _step = 67; _t = 0;
                break;
            case 67 when _t > 0.1f && _t < 0.2f:
                Input.ActionRelease(GameActions.Reload);
                Check(_player.Weapons!.Active!.Reloading, "reload starts");
                _step = 68; _t = 0;
                break;
            case 68 when _t > _player.Weapons!.Active!.Definition.ReloadSeconds + 0.3f:
                {
                    var w = _player.Weapons!;
                    Check(!w.Active!.Reloading && w.Active.Magazine == w.Active.Definition.MagazineSize + 1, $"reload fills the magazine (+1 chambered: {w.Active.Magazine})");
                    Input.ActionPress(GameActions.NextWeapon);
                }
                _step = 69; _t = 0;
                break;
            case 69 when _t > 1.4f:
                {
                    Input.ActionRelease(GameActions.NextWeapon);
                    var w = _player.Weapons!;
                    Check(w.Active!.Definition.Name == "Pistol" && w.ActiveView!.Drawn >= 0.99f && w.Rig!.Weapons[0].Drawn <= 0.01f, $"switch: pistol drawn, rifle slung ({w.Active.Definition.Name}, drawn {w.ActiveView!.Drawn:0.00})");
                    _shotsBefore = w.ShotsFired;
                    Input.ActionPress(GameActions.Fire);
                }
                _step = 70; _t = 0;
                break;
            case 70 when _t > 0.6f:
                Input.ActionRelease(GameActions.Fire);
                Check(_player.Weapons!.ShotsFired - _shotsBefore == 1, $"pistol is semi-auto: holding the trigger fires once ({_player.Weapons!.ShotsFired - _shotsBefore} shots)");
                Input.ActionPress(GameActions.NextWeapon); // back to the (longer) rifle for the wall check
                _step = 75; _t = 0;
                break;
            case 75 when _t > 0.1f && _t < 0.2f:
                Input.ActionRelease(GameActions.NextWeapon);
                _step = 76; _t = 0;
                break;
            case 76 when _t > 1.4f:
                // Obstruction: right up against the long wall (its face is at z = -15.7), facing it.
                TeleportFacingWall();
                _step = 71; _t = 0;
                break;
            case 71 when _t > 0.8f:
                {
                    var w = _player.Weapons!;
                    _shotsBefore = w.ShotsFired;
                    Check(w.Obstructed && w.Active!.Definition.Name == "Carbine", $"rifle barrel against the wall: weapon pulled in (obstructed={w.Obstructed}, {w.Active!.Definition.Name})");
                    Input.ActionPress(GameActions.Fire);
                }
                _step = 72; _t = 0;
                break;
            case 72 when _t > 0.3f:
                Check(_player.Weapons!.BlockedAt != null, "barrel against the wall: the red X marks the wall while trying to fire");
                Input.ActionRelease(GameActions.Fire);
                Check(_player.Weapons!.ShotsFired == _shotsBefore, $"can't fire while obstructed ({_player.Weapons!.ShotsFired - _shotsBefore} shots)");
                Teleport(new Vector3(-12f, 0.05f, -13.5f));
                _step = 73; _t = 0;
                break;
            case 73 when _t > 0.6f:
                Check(!_player.Weapons!.Obstructed, "stepping back from the wall frees the weapon");
                // Peeking past the end of the long wall (x = -7): the camera sees past it, the muzzle doesn't.
                Teleport(new Vector3(-7.4f, 0.05f, -14.0f));
                _player.CameraRig.AddLook(-_player.CameraRig.Yaw, -_player.CameraRig.Pitch);
                _step = 77; _t = 0;
                break;
            case 77 when _t > 0.8f:
                {
                    var w = _player.Weapons!;
                    Check(w.BlockedAt != null && !w.Obstructed, $"peeking past a corner: crosshair marks where the blocked shot would land ({(w.BlockedAt?.Snapped(Vector3.One * 0.01f).ToString() ?? "no mark")})");
                    Input.ActionRelease(GameActions.Aim);
                }
                _step = 74; _t = 0;
                break;
            case 74:
                foreach (var d in Dummies()) d.Reset();
                Teleport(new Vector3(0, 0.05f, 4));
                _step = 1; _t = 0;
                Input.ActionPress(GameActions.MoveForward);
                break;

            // Run → sprint → slide → crouch
            case 1 when _t > 1.0f:
                Check(m.Speed > m.Settings.RunSpeed * 0.9f, $"run speed {m.Speed:0.00}");
                Check(m.StateLabel == "Walking", $"label while moving = {m.StateLabel}");
                Input.ActionPress(GameActions.Sprint);
                Next();
                break;
            case 2 when _t > 1.0f:
                Check(m.IsSprinting && m.Speed > m.Settings.SprintSpeed * 0.9f, $"sprint speed {m.Speed:0.00}");
                Check(m.StateLabel == "Sprinting", $"label while sprinting = {m.StateLabel}");
                Input.ActionPress(GameActions.Crouch);
                Next();
                break;
            case 3 when _t > 0.05f:
                Input.ActionRelease(GameActions.Crouch);
                Check(m.Stance == Muse.Core.Movement.Stance.Sliding, $"slide stance {m.Stance}");
                Input.ActionRelease(GameActions.Sprint);
                Next();
                break;
            case 4 when _t > 1.5f:
                Check(m.Stance == Muse.Core.Movement.Stance.Crouching, $"crouch after slide {m.Stance}");
                Check(pos.Z < -5f, $"moved forward to z={pos.Z:0.0}");
                ReleaseAll();
                Input.ActionPress(GameActions.Crouch); // stand back up
                Next();
                break;

            // Stairs: walk up 8 x 0.2 m steps onto a 1.6 m platform.
            case 5 when _t > 0.1f:
                Input.ActionRelease(GameActions.Crouch);
                Teleport(new Vector3(-6, 0.05f, 2.4f));
                Input.ActionPress(GameActions.MoveBack); // camera faces -Z, stairs rise toward +Z
                _maxY = 0;
                Next();
                break;
            case 6:
                _maxY = Mathf.Max(_maxY, pos.Y);
                if (_t < 2.0f)
                    break;
                Check(_maxY > 1.5f, $"climbed stairs to y={_maxY:0.00}");
                ReleaseAll();
                _step = 20; _t = 0; // stair stall tests, then back to 7
                break;

            // Stair stall tests: slow walk up, diagonal up, walk down. A stall = the
            // character barely moving for 0.15 s while the stick is held.
            case 20 when _t > 0.2f:
                StartStairRun(new Vector3(-6, 0.05f, 2.4f), GameActions.MoveBack, 0.45f, null);
                break;
            case 21:
                if (StairRun("slow walk up stairs", climbing: true)) _step = 22;
                break;
            case 22:
                StartStairRun(new Vector3(-6.8f, 0.05f, 2.6f), GameActions.MoveBack, 1f, GameActions.MoveRight);
                break;
            case 23:
                if (StairRun("diagonal walk up stairs", climbing: true)) _step = 24;
                break;
            case 24:
                StartStairRun(new Vector3(-6, 1.65f, 7.6f), GameActions.MoveForward, 1f, null);
                break;
            case 25:
                if (StairRun("walk down stairs", climbing: false)) { _step = 26; _t = 0; }
                break;

            // Stand still part-way up the stairs: every planted foot must rest on its step.
            case 26:
                ReleaseAll();
                Teleport(new Vector3(-6, 0.05f, 2.4f));
                Input.ActionPress(GameActions.MoveBack, 0.6f);
                _step = 27; _t = 0;
                break;
            case 27 when pos.Z > 4.75f || _t > 6f:
                Input.ActionRelease(GameActions.MoveBack);
                _footWorst = 0; _footSamples = 0;
                _step = 28; _t = 0;
                break;
            case 28:
                if (_t > 1.0f && _player.Model.Grounding is { } g)
                    for (var f = 0; f < 2; f++)
                        if (g.FootPlanted[f] > 0.8f)
                        {
                            _footWorst = Mathf.Max(_footWorst, Mathf.Abs(g.FootGap[f]));
                            _footSamples++;
                        }
                if (_t < 2.0f) break;
                Check(_footSamples > 0 && _footWorst < 0.03f, $"standing on stairs: planted feet on their steps (worst gap {_footWorst * 100:0.0} cm, y={pos.Y:0.00})");
                _step = 7; _t = 0;
                break;

            // Tunnel: 1.3 m ceiling; must not be able to stand inside.
            case 7 when _t > 0.2f:
                Teleport(new Vector3(14, 0.05f, 7.5f));
                Input.ActionPress(GameActions.Crouch);
                Next();
                break;
            case 8 when _t > 0.05f:
                Input.ActionRelease(GameActions.Crouch);
                Check(m.Stance == Muse.Core.Movement.Stance.Crouching, $"crouched before tunnel {m.Stance}");
                Input.ActionPress(GameActions.MoveForward);
                Next();
                break;
            case 9 when pos.Z > 4.5f:
                break;
            case 9 when pos.Z > 0.5f && _t <= 8f:
                _maxHead = Mathf.Max(_maxHead, HeadTop());
                break;
            case 9:
                Check(pos.Z < 0.5f, $"crouch-walked into tunnel z={pos.Z:0.0}");
                Check(_maxHead <= 1.3f, $"head stays under the 1.3 m tunnel roof (highest {_maxHead:0.00} m)");
                Input.ActionPress(GameActions.Crouch); // try to stand up inside
                Next();
                break;
            case 10 when _t > 0.1f:
                Input.ActionRelease(GameActions.Crouch);
                Check(m.Stance == Muse.Core.Movement.Stance.Crouching, $"cannot stand inside tunnel {m.Stance}");
                Check(pos.Y < 0.2f, $"not lifted onto/into roof y={pos.Y:0.00}");
                Next();
                break;
            case 11 when pos.Z < -6.5f || _t > 8f:
                Input.ActionPress(GameActions.Crouch); // stand once out
                Next();
                break;
            case 12 when _t > 0.1f:
                Input.ActionRelease(GameActions.Crouch); // a tap stands up on release (a hold would go prone)
                _step = 78; _t = 0;
                break;
            case 78 when _t > 0.1f:
                Check(m.Stance == Muse.Core.Movement.Stance.Standing, $"stands after leaving tunnel {m.Stance}");
                ReleaseAll();
                _step = 13; _t = 0;
                break;

            // Camera vs wall: back into the long wall (z = -16) with the camera behind;
            // the lens must stay on the player's side and never inside the wall.
            case 13:
                Teleport(new Vector3(-12, 0.05f, -17.2f));
                Input.ActionPress(GameActions.MoveBack); // backs toward +Z, into the wall
                Next();
                break;
            case 14:
                {
                    var c = _player.CameraRig.Camera.GlobalPosition;
                    if (_t > 0.6f)
                        _camJitter = Mathf.Max(_camJitter, c.DistanceTo(_lastCam));
                    _lastCam = c;
                    if (_t <= 1.2f)
                        break;
                }
                Check(_camJitter < 0.02f, $"camera steady while pushing into wall (max frame jump {_camJitter * 100:0.0} cm)");
                var cam = _player.CameraRig.Camera.GlobalPosition;
                var inside = GetWorld3D().DirectSpaceState.IntersectPoint(new PhysicsPointQueryParameters3D { Position = cam, CollisionMask = 1 }).Count > 0;
                Check(!inside && cam.Z < -16.3f, $"camera stays out of the wall (z={cam.Z:0.00}, inside={inside})");
                ReleaseAll();
                // Then stand still next to the wall and swing the camera around into it.
                _camJitter = 0;
                _lastCam = _player.CameraRig.Camera.GlobalPosition;
                _player.CameraRig.AddLook(-90, 0);
                Next();
                break;
            case 15 when _t < 0.3f:
                _lastBack = _player.CameraRig.BackLength;
                _lastBackDelta = 0;
                _reversals = 0;
                _clipFrames = 0;
                break;
            case 15:
                {
                    // Sweep the camera slowly around while standing against the wall and count
                    // how often the camera distance flips between moving in and out (= jitter).
                    _player.CameraRig.AddLook(40f * (float)GetPhysicsProcessDeltaTime(), 0);
                    // Every frame: the lens must keep clear of the wall (no clipping).
                    var lens = _player.CameraRig.Camera.GlobalPosition;
                    var clearance = _clearanceQuery;
                    clearance.Transform = new Transform3D(Basis.Identity, lens);
                    var hits = GetWorld3D().DirectSpaceState.IntersectShape(clearance, 4);
                    if (hits.Count > 0)
                    {
                        _clipFrames++;
                    }
                    var back = _player.CameraRig.BackLength;
                    var d = back - _lastBack;
                    if (Mathf.Abs(d) > 0.002f)
                    {
                        if (_lastBackDelta != 0 && Mathf.Sign(d) != Mathf.Sign(_lastBackDelta))
                            _reversals++;
                        _lastBackDelta = d;
                    }
                    _lastBack = back;
                    if (_t < 9.3f)
                        break;
                }
                Check(_reversals <= 6, $"camera doesn't jitter against the wall ({_reversals} in/out reversals over a full turn)");
                Check(_clipFrames == 0, $"camera never closer than 10 cm to the wall while turning ({_clipFrames} frames too close)");
                _clipFrames = 0;
                _step = 30; _t = 0;
                break;

            // Fast flick (500°/s, like a quick mouse swing) along the wall: still no clipping.
            case 30:
                {
                    _player.CameraRig.AddLook(500f * (float)GetPhysicsProcessDeltaTime(), 0);
                    var clearance = _clearanceQuery;
                    clearance.Transform = new Transform3D(Basis.Identity, _player.CameraRig.Camera.GlobalPosition);
                    if (GetWorld3D().DirectSpaceState.IntersectShape(clearance, 1).Count > 0)
                        _clipFrames++;
                    if (_t < 3f)
                        break;
                }
                Check(_clipFrames == 0, $"no clipping during fast camera flicks along the wall ({_clipFrames} frames too close)");
                _step = 16; _t = 0;
                break;

            // Mouse look turns the camera (only checkable when the mouse can be captured).
            case 16:
                if (Input.MouseMode == Input.MouseModeEnum.Captured)
                {
                    var before = _player.CameraRig.Yaw;
                    Input.ParseInputEvent(new InputEventMouseMotion { Relative = new Vector2(100, 0) });
                    Input.FlushBufferedEvents();
                    Check(Mathf.Abs(_player.CameraRig.Yaw - before) > 1f, $"mouse look yaw {before:0.0} -> {_player.CameraRig.Yaw:0.0}");
                }
                else
                {
                    GD.Print("[SelfTest] skip mouse look (mouse can't be captured on this display server)");
                }
                Next();
                break;

            // Prone: hold crouch -> crouch at once, then prone; shoot and crawl prone; hold to get up.
            case 17:
                ReleaseAll();
                Teleport(new Vector3(25, 0.05f, 25));
                Input.ActionPress(GameActions.Crouch);
                _step = 80; _t = 0;
                break;
            case 80 when _t > 0.05f:
                Check(m.Stance == Muse.Core.Movement.Stance.Crouching, $"crouch button: crouches at once ({m.Stance})");
                _step = 81; _t = 0;
                break;
            case 81 when _t > 0.5f:
                Check(m.Stance == Muse.Core.Movement.Stance.GoingProne, $"holding crouch: going prone ({m.Stance})");
                _step = 82; _t = 0;
                break;
            case 82 when _t > 1.3f:
                Input.ActionRelease(GameActions.Crouch);
                Check(m.Stance == Muse.Core.Movement.Stance.Prone && _player.Lying, $"lying prone ({m.Stance}, lying={_player.Lying})");
                _shotsBefore = _player.Weapons!.ShotsFired;
                Input.ActionPress(GameActions.Fire);
                _step = 83; _t = 0;
                break;
            case 83 when _t > 0.4f:
                Input.ActionRelease(GameActions.Fire);
                Check(_player.Weapons!.ShotsFired > _shotsBefore, $"can shoot while prone ({_player.Weapons!.ShotsFired - _shotsBefore} shots, {_player.Weapons!.LastResult})");
                Check(m.Stance == Muse.Core.Movement.Stance.Prone, $"still prone after releasing crouch ({m.Stance})");
                Input.ActionPress(GameActions.MoveForward);
                _step = 84; _t = 0;
                break;
            case 84 when _t > 1.2f:
                Check(m.StateLabel == "Crawling" && Mathf.Abs(m.Speed - m.Settings.ProneSpeed) < 0.15f, $"crawling at {m.Speed:0.00} m/s ({m.StateLabel})");
                Input.ActionRelease(GameActions.MoveForward);
                Input.ActionPress(GameActions.Crouch);
                _step = 85; _t = 0;
                break;
            case 85 when _t > 0.6f:
                Input.ActionRelease(GameActions.Crouch);
                Check(m.Stance == Muse.Core.Movement.Stance.GettingUp && m.GetUpTarget == Muse.Core.Movement.Stance.Standing, $"holding crouch while prone: getting up ({m.Stance} -> {m.GetUpTarget})");
                _step = 86; _t = 0;
                break;
            case 86 when _t > 1.5f:
                Check(m.Stance == Muse.Core.Movement.Stance.Standing && !_player.Lying, $"back on the feet ({m.Stance})");
                // No room to lie down: facing a wall right in front.
                TeleportFacingWall();
                Input.ActionPress(GameActions.Crouch);
                _step = 87; _t = 0;
                break;
            case 87 when _t > 0.8f:
                Check(m.Stance == Muse.Core.Movement.Stance.Crouching, $"no room to lie down at a wall: stays crouched ({m.Stance})");
                ReleaseAll();
                _step = 91; _t = 0;
                break;

            // Ragdolls, the body limit and hit reactions (task 1.7).
            case 91 when _t > 0.1f:
            {
                foreach (var d in Dummies()) d.Reset();
                Muse.Combat.BodyManager.Settings.SettleSeconds = 1.5f;
                var a = Dummy(0);
                _hipsBefore = a.GlobalPosition.Y + 1f;
                a.Health.TakeDamage(new Muse.Core.Combat.Damage(Muse.Core.Combat.HitZone.Head, Muse.Core.Combat.DamageType.Bullet, 200f), a.GlobalPosition + Vector3.Up * 1.6f, Vector3.Back);
                // A non-lethal arm hit on another dummy: it should jolt.
                var c = Dummy(2);
                c.Health.TakeDamage(new Muse.Core.Combat.Damage(Muse.Core.Combat.HitZone.RightArm, Muse.Core.Combat.DamageType.Bullet, 10f), c.GlobalPosition + Vector3.Up * 1.3f, Vector3.Back);
                _step = 92; _t = 0;
                break;
            }
            case 92 when _t > 0.12f:
                Check((Dummy(2).Model.Reactions?.CurrentDegrees ?? 0f) > 1f, $"an arm hit jolts the dummy ({Dummy(2).Model.Reactions?.CurrentDegrees ?? 0f:0.0} deg)");
                Check(Dummy(0).Model.Ragdoll?.State == Muse.Characters.RagdollModifier.Phase.Simulating, $"a killed dummy goes limp ({Dummy(0).Model.Ragdoll?.State})");
                _step = 93; _t = 0;
                break;
            case 93 when _t > 2.2f:
            {
                var r = Dummy(0).Model.Ragdoll!;
                Check(r.State == Muse.Characters.RagdollModifier.Phase.Frozen, $"the body settles and freezes, no physics left ({r.State}, {r.BodyCount} bodies)");
                var hips = Dummy(0).Model.Skeleton!.GlobalTransform * Dummy(0).Model.Skeleton!.GetBoneGlobalPose(Dummy(0).Model.Skeleton!.FindBone("Hips"));
                Check(hips.Origin.Y < _hipsBefore - 0.5f, $"the body ends up on the ground (hips at {hips.Origin.Y:0.00} m)");
                Check(Muse.Combat.BodyManager.Instance.Count == 1, $"the body is counted ({Muse.Combat.BodyManager.Instance.Count})");
                // Body limit 1: a second death removes the first body.
                Muse.Combat.BodyManager.Settings.MaxBodies = 1;
                var b = Dummy(1);
                b.Health.TakeDamage(new Muse.Core.Combat.Damage(Muse.Core.Combat.HitZone.Head, Muse.Core.Combat.DamageType.Bullet, 200f), b.GlobalPosition + Vector3.Up * 1.6f, Vector3.Back);
                _step = 94; _t = 0;
                break;
            }
            case 94 when _t > 0.1f:
                Check(Dummy(0).Removed && !Dummy(1).Removed, $"over the body limit: the oldest body is removed ({Dummy(0).Removed}, {Dummy(1).Removed})");
                Muse.Combat.BodyManager.Settings.MaxBodies = Muse.Core.Combat.BodySettings.High().MaxBodies;
                Muse.Combat.BodyManager.Settings.SettleSeconds = Muse.Core.Combat.BodySettings.High().SettleSeconds;
                foreach (var d in Dummies()) d.Reset();
                Check(!Dummy(0).Removed && Dummy(0).Visible && Muse.Combat.BodyManager.Instance.Count == 0, "reset brings removed dummies back");
                // Shot in the leg: stumble.
                _player.Health.TakeDamage(new Muse.Core.Combat.Damage(Muse.Core.Combat.HitZone.LeftLeg, Muse.Core.Combat.DamageType.Bullet, 10f), _player.GlobalPosition + Vector3.Up * 0.5f, Vector3.Back);
                _step = 95; _t = 0;
                break;
            case 95 when _t > 0.1f:
                Check(_player.Movement.IsStumbling, $"a leg hit makes the player stumble ({_player.Movement.StateLabel})");
                Check(_player.CameraRig.CurrentShake > 0f || _player.LastReaction != null, "a hit shakes the player's camera");
                _player.Health.Model.Reset();
                _step = 90; _t = 0;
                break;

            case 90:
                GD.Print(_failures.Count == 0 ? "SELFTEST PASS" : "SELFTEST FAIL: " + string.Join("; ", _failures));
                GetTree().Quit(_failures.Count == 0 ? 0 : 1);
                Next();
                break;
        }
    }

    private float _hipsBefore;

    private void Check(bool ok, string what)
    {
        GD.Print($"[SelfTest] {(ok ? "ok  " : "FAIL")} {what}");
        if (!ok)
            _failures.Add(what);
    }

    private StaticBody3D Box(Vector3 position, Vector3 size, Color color, bool grid = false)
    {
        var body = new StaticBody3D { Position = position, CollisionLayer = 1 };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        var material = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.9f };
        if (grid)
        {
            material.Uv1Triplanar = true;
            material.Uv1Scale = new Vector3(0.5f, 0.5f, 0.5f);
            material.AlbedoTexture = GridTexture();
        }
        body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = material });
        AddChild(body);
        return body;
    }

    private static Texture2D GridTexture()
    {
        var image = Image.CreateEmpty(64, 64, false, Image.Format.Rgb8);
        image.Fill(Colors.White);
        for (var i = 0; i < 64; i++)
        {
            image.SetPixel(i, 0, new Color(0.75f, 0.75f, 0.75f));
            image.SetPixel(0, i, new Color(0.75f, 0.75f, 0.75f));
        }
        return ImageTexture.CreateFromImage(image);
    }

    private void BuildHud()
    {
        var hud = new CanvasLayer { Name = "Hud" };
        AddChild(hud);

        var dot = new ColorRect
        {
            Color = new Color(1, 1, 1, 0.85f),
            Size = new Vector2(4, 4),
            AnchorLeft = 0.5f, AnchorTop = 0.5f, AnchorRight = 0.5f, AnchorBottom = 0.5f,
            OffsetLeft = -2, OffsetTop = -2, OffsetRight = 2, OffsetBottom = 2,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        hud.AddChild(dot);

        var help = new VBoxContainer
        {
            AnchorTop = 1, AnchorBottom = 1,
            OffsetLeft = 20, OffsetTop = -380, OffsetBottom = -20, OffsetRight = 620,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        hud.AddChild(help);
        foreach (var (action, text) in new[]
                 {
                     (GameActions.Sprint, "Sprint"),
                     (GameActions.Crouch, "Tap: crouch / stand · Hold: prone / get up  (while sprinting: slide)"),
                     (GameActions.Aim, "Aim"),
                     (GameActions.SwapShoulder, "Swap shoulder"),
                     (GameActions.Fire, "Fire (rifle: full auto, pistol: semi-auto)"),
                     (GameActions.Reload, "Reload"),
                     (GameActions.NextWeapon, "Switch weapon (rifle / pistol)"),
                     (GameActions.Interact, "Hold next to a downed character: stabilise"),
                     (GameActions.DebugMenu, "Debug menu"),
                 })
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            row.AddChild(new PromptGlyph { Action = action, GlyphHeight = 30 });
            var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
            label.AddThemeColorOverride("font_outline_color", Colors.Black);
            label.AddThemeConstantOverride("outline_size", 6);
            row.AddChild(label);
            help.AddChild(row);
        }
    }
}
