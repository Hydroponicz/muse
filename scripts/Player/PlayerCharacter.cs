using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using Muse.Core.Combat;
using Muse.Characters;
using Muse.Combat;
using Muse.Core.Debug;
using Muse.Core.Input;
using Muse.Core.Movement;
using Muse.Debug;
using Muse.InputSystem;
using Vec2 = System.Numerics.Vector2;

namespace Muse.Player;

/// <summary>
/// Player-controlled character (placeholder capsule until the rigged
/// humanoid arrives). Movement rules come from <see cref="MovementModel"/>;
/// this node handles physics, the camera and visuals.
/// </summary>
public partial class PlayerCharacter : CharacterBody3D
{
    public const float StandingHeight = 1.8f;
    public const float CrouchHeight = 1.1f;
    public const float ProneHeight = 0.5f;
    public const float ProneRadius = 0.25f;
    public const float Radius = 0.35f;

    public MovementModel Movement { get; } = new(new MovementSettings());
    public ThirdPersonCamera CameraRig { get; private set; } = null!;
    public float TurnSpeed { get; set; } = 12f; // rad/s toward movement direction
    public float ProneTurnSpeed { get; set; } = 3f;
    public float StepHeight { get; set; } = 0.35f; // tallest step climbed without jumping (stairs, kerbs)
    public float HideWhenCameraCloserThan { get; set; } = 0.75f;
    public bool ShowDebug { get; set; }
    public bool ShowAimLaser { get; set; }

    private CollisionShape3D _collision = null!;
    private CapsuleShape3D _capsule = null!;
    private Node3D _visual = null!;
    private Node3D _capsuleVisual = null!;
    private CharacterModel _model = null!;
    private MeshInstance3D _skeletonLines = null!;
    private ImmediateMesh _skeletonMesh = null!;
    public bool ShowSkeleton { get; set; }
    public CharacterModel Model => _model;
    /// <summary>Set by the combat system while the player is treating a casualty.</summary>
    public bool Treating { get; set; }

    /// <summary>Where a shot from the player would go: origin, end point, whether something
    /// other than the crosshair target is in the way, and what it hit. One calculation shared by
    /// the aim laser and the (test) gun, so the laser always shows the real shot.</summary>
    public (Vector3 From, Vector3 To, bool Blocked, Godot.Collections.Dictionary Hit) ShotPath(uint mask)
    {
        var exclude = new Godot.Collections.Array<Rid>(Rigs.Select(b => b.GetRid()));
        // From the gun's muzzle (not the camera), so shots can't go around corners the gun can't clear.
        var from = Weapons?.MuzzlePosition ?? GlobalPosition + Vector3.Up * 1.4f;
        var aimed = CameraRig.AimPoint(300f, mask, exclude);
        _laserRay.From = from;
        _laserRay.To = from + (aimed - from).Normalized() * Mathf.Max(from.DistanceTo(aimed) + 0.3f, 1f);
        _laserRay.CollisionMask = mask;
        _laserRay.CollideWithAreas = true;
        _laserRay.Exclude = exclude;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(_laserRay);
        var end = hit.Count > 0 ? (Vector3)hit["position"] : aimed;
        var blocked = hit.Count > 0 && end.DistanceTo(aimed) > 0.1f;
        return (from, end, blocked, hit);
    }
    public HealthComponent Health { get; private set; } = null!;
    public PlayerWeapons? Weapons { get; private set; }
    public HitBoxRig? HitBoxes { get; private set; }
    /// <summary>The player's own hitboxes (excluded from the player's own shots).</summary>
    public System.Collections.Generic.IEnumerable<HitBox> Rigs => HitBoxes?.Boxes ?? System.Array.Empty<HitBox>();
    private ShapeCast3D _headroom = null!;
    private ShapeCast3D _crouchRoom = null!;
    private bool _crouchBlocked;
    // Reused by the step climb (per-frame allocations leak warnings at exit).
    private readonly KinematicCollision3D _stepBlocked = new(), _stepUp = new(), _stepDown = new();
    /// <summary>Lying body (prone): a long low capsule from the hands to the feet.</summary>
    private CollisionShape3D _proneBody = null!;
    private readonly PhysicsShapeQueryParameters3D _proneQuery = new() { Shape = new BoxShape3D { Size = new Vector3(0.5f, 0.3f, 1.75f) }, CollisionMask = 1 };

    /// <summary>0 standing / crouching, 1 lying prone; eases through going prone and getting up.</summary>
    public float ProneAmount => Movement.Stance switch
    {
        Stance.Prone => 1f,
        Stance.GoingProne => Mathf.Clamp(Movement.StanceTime / Mathf.Max(Movement.TransitionSeconds, 0.01f), 0f, 1f),
        Stance.GettingUp => 1f - Mathf.Clamp(Movement.StanceTime / Mathf.Max(Movement.TransitionSeconds, 0.01f), 0f, 1f),
        _ => 0f,
    };
    /// <summary>The body is on the ground (the lying collision shape is used).</summary>
    public bool Lying => ProneAmount > 0.5f;
    private Label3D _debugLabel = null!;
    private MeshInstance3D _laser = null!;
    private StandardMaterial3D _laserMaterial = null!;
    private readonly PhysicsRayQueryParameters3D _laserRay = new();
    private MeshInstance3D _laserDot = null!;
    private float _visualStepOffset;
    private float _timeSinceFloor;
    private bool _hiddenForCamera;
    private Vector3 _spawn;
    private readonly List<IDisposable> _debugCommands = new();
    private float _gravity;

    public override void _Ready()
    {
        _gravity = (float)ProjectSettings.GetSetting("physics/3d/default_gravity");
        _spawn = GlobalPosition;
        CollisionLayer = 2;
        CollisionMask = 1;
        FloorSnapLength = 0.3f;
        FloorMaxAngle = Mathf.DegToRad(46f);

        _capsule = new CapsuleShape3D { Radius = Radius, Height = StandingHeight };
        _collision = new CollisionShape3D { Shape = _capsule, Position = Vector3.Up * StandingHeight / 2f };
        AddChild(_collision);

        _visual = new Node3D { Name = "Visual" };
        AddChild(_visual);

        _model = new CharacterModel { Name = "Soldier" };
        _visual.AddChild(_model);
        Health = new HealthComponent { Name = "Health", DisplayName = "You" };
        AddChild(Health);
        Health.Hit += OnHit;
        Health.StateChanged += s => OnVitalStateChanged((VitalState)s);
        Weapons = new PlayerWeapons { Name = "Weapons", Player = this };
        AddChild(Weapons);
        Callable.From(() =>
        {
            HitBoxes = new HitBoxRig { Name = "HitBoxes", Skeleton = _model.Skeleton!, Health = Health };
            AddChild(HitBoxes);
        }).CallDeferred();

        // Grey-box capsule (debug toggle: Player → Show capsule).
        _capsuleVisual = new Node3D { Name = "Capsule", Visible = false };
        _visual.AddChild(_capsuleVisual);
        var body = new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = Radius, Height = StandingHeight },
            Position = Vector3.Up * StandingHeight / 2f,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.32f, 0.4f) },
        };
        body.Name = "Body";
        _capsuleVisual.AddChild(body);
        var nose = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.18f, 0.1f, 0.25f) },
            Position = new Vector3(0, 1.55f, -0.32f),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.75f, 0.25f) },
        };
        _capsuleVisual.AddChild(nose);

        var boneMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.2f, 1f, 0.5f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            NoDepthTest = true,
        };
        _skeletonMesh = new ImmediateMesh();
        _skeletonLines = new MeshInstance3D { Mesh = _skeletonMesh, MaterialOverride = boneMaterial, TopLevel = true, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_skeletonLines);

        // Is there room to stand up?
        // Sweeps a sphere from the crouched head to where the standing head would be.
        _headroom = new ShapeCast3D
        {
            Shape = new SphereShape3D { Radius = Radius * 0.9f },
            Position = Vector3.Up * (CrouchHeight - Radius),
            TargetPosition = Vector3.Up * (StandingHeight - CrouchHeight + 0.05f),
            CollisionMask = 1,
            Enabled = true,
        };
        AddChild(_headroom);
        // Room to get up from prone to a crouch.
        _crouchRoom = new ShapeCast3D
        {
            Shape = new SphereShape3D { Radius = ProneRadius * 1.1f },
            Position = Vector3.Up * (ProneRadius * 1.2f),
            TargetPosition = Vector3.Up * (CrouchHeight - ProneRadius * 2.4f + 0.02f),
            CollisionMask = 1,
            Enabled = true,
        };
        AddChild(_crouchRoom);
        _proneBody = new CollisionShape3D
        {
            Name = "ProneBody",
            Shape = new CapsuleShape3D { Radius = 0.18f, Height = 1.75f },
            Position = Vector3.Up * 0.2f,
            RotationDegrees = new Vector3(90, 0, 0), // capsule axis along the body (forward / back)
            Disabled = true,
        };
        AddChild(_proneBody);

        _debugLabel = new Label3D
        {
            Position = Vector3.Up * 2.2f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 28,
            OutlineSize = 8,
            NoDepthTest = true,
            Visible = false,
        };
        AddChild(_debugLabel);

        CameraRig = new ThirdPersonCamera { Name = "CameraRig", Target = this };
        AddChild(CameraRig);

        // Debug aim laser (purple line straight out of the barrel).
        var laserMaterial = _laserMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.75f, 0.2f, 1f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            NoDepthTest = true,
        };
        _laser = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.025f, 0.025f, 1f) }, MaterialOverride = laserMaterial, TopLevel = true, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_laser);
        _laserDot = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.05f, Height = 0.1f }, MaterialOverride = laserMaterial, TopLevel = true, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_laserDot);

        Input.MouseMode = Input.MouseModeEnum.Captured;
        RegisterDebugCommands();
    }

    public override void _ExitTree()
    {
        foreach (var handle in _debugCommands)
            handle.Dispose();
        _debugCommands.Clear();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        // Click back into the game after the mouse was released.
        if (e is InputEventMouseButton { Pressed: true } && Input.MouseMode != Input.MouseModeEnum.Captured)
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
            GetViewport().SetInputAsHandled();
        }
        else if (e.IsActionPressed(GameActions.Pause))
        {
            Input.MouseMode = Input.MouseMode == Input.MouseModeEnum.Captured
                ? Input.MouseModeEnum.Visible
                : Input.MouseModeEnum.Captured;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        var dt = (float)delta;
        var aimHeld = Input.IsActionPressed(GameActions.Aim);
        // Pointing the weapon (aiming, or just hip-fired): face the crosshair, aiming speed limits.
        var aiming = aimHeld || (Weapons?.Pointing ?? false);

        var stick = Input.GetVector(GameActions.MoveLeft, GameActions.MoveRight, GameActions.MoveForward, GameActions.MoveBack);
        if (!Health.Model.IsAlive)
            stick = Vector2.Zero; // downed or dead: can't move (crawling is an open design question)
        var world = CameraRig.FlatRight * stick.X - CameraRig.FlatForward * stick.Y;

        Movement.SprintMode = InputDevices.Instance.ActiveFamily.IsGamepad() ? SprintMode.Toggle : SprintMode.Hold;
        // Closing the debug menu with Circle (= Crouch on a controller) must not crouch / get up:
        // ignore the crouch button until it's released.
        if (Muse.Debug.DebugMenu.Instance is { ClosedAtPhysicsFrame: > 0 } menu && Engine.GetPhysicsFrames() - menu.ClosedAtPhysicsFrame <= 2)
            _crouchBlocked = true;
        if (_crouchBlocked && !Input.IsActionPressed(GameActions.Crouch))
            _crouchBlocked = false;
        var crouchHeld = !_crouchBlocked && Input.IsActionPressed(GameActions.Crouch);

        Movement.SyncVelocity(new Vec2(Velocity.X, Velocity.Z));
        Movement.Step(new MoveInput
        {
            Direction = new Vec2(world.X, world.Z),
            SprintHeld = Input.IsActionPressed(GameActions.Sprint),
            SprintPressed = Input.IsActionJustPressed(GameActions.Sprint),
            CrouchPressed = crouchHeld && Input.IsActionJustPressed(GameActions.Crouch),
            CrouchHeld = crouchHeld,
            Aiming = aiming,
            CanStand = !_headroom.IsColliding() && (!Movement.IsProneOrTransition || !_crouchRoom.IsColliding()),
            CanCrouch = !_crouchRoom.IsColliding(),
            CanProne = RoomToLie(Rotation.Y),
            Facing = aiming ? new Vec2(CameraRig.FlatForward.X, CameraRig.FlatForward.Z) : default,
        }, dt);

        var v = Movement.Velocity;
        var vertical = IsOnFloor() ? 0f : Velocity.Y - _gravity * dt;
        Velocity = new Vector3(v.X, vertical, v.Y);
        TryStepUp(dt);
        MoveAndSlide();
        _timeSinceFloor = IsOnFloor() ? 0f : _timeSinceFloor + dt;

        UpdateStanceShape(dt);
        UpdateFacing(aiming, dt);

        CameraRig.Aiming = aimHeld; // zoom only when actually aiming
        CameraRig.Crouched = Movement.Stance != Stance.Standing;
        CameraRig.Prone = Lying;

        if (_debugLabel.Visible = ShowDebug)
            _debugLabel.Text = $"{Movement.StateLabel}{(aiming ? " · Aiming" : "")}\n{Movement.Speed:0.0} m/s" +
                               (_model.Duck is { BendDegrees: > 1f } duck ? $"\nDucking {duck.BendDegrees:0}°" : "") +
                               (_model.Grounding is { } g ? $"\nFeet {g.Shift * 100:+0.0;-0.0;0} cm, gap {g.Gap * 100:0.0} cm" : "");
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;

        // Smooth out the instant lift from climbing a step.
        _visualStepOffset = Mathf.Lerp(_visualStepOffset, 0f, 1f - Mathf.Exp(-18f * dt));
        _visual.Position = new Vector3(0, _visualStepOffset, 0);

        // Hide the character (keep its shadow) when the camera is pushed into it, e.g. backing into a wall.
        var chest = GlobalPosition + Vector3.Up * (_capsule.Height * 0.6f);
        // Hysteresis so it doesn't flicker when the camera hovers at the threshold.
        var distance = CameraRig.DistanceTo(chest);
        var hidden = _hiddenForCamera ? distance < HideWhenCameraCloserThan + 0.15f : distance < HideWhenCameraCloserThan;
        if (hidden != _hiddenForCamera)
        {
            _hiddenForCamera = hidden;
            SetCastShadowOnly(_visual, hidden);
        }

        UpdateAimLaser();
        UpdateModel();
        DrawSkeleton();
    }

    private void UpdateModel()
    {
        _model.Speed = new Vector2(Velocity.X, Velocity.Z).Length();
        // Velocity in the character's own frame (x = right, y = forward; forward is -Z).
        var local = GlobalBasis.Inverse() * new Vector3(Velocity.X, 0, Velocity.Z);
        _model.LocalVelocity = new Vector2(local.X, -local.Z);
        _model.Directional = (Input.IsActionPressed(GameActions.Aim) || (Weapons?.Pointing ?? false)) && Movement.Stance == Stance.Standing;
        _model.TransitionSeconds = Movement.TransitionSeconds;
        _model.GetUpToCrouch = Movement.GetUpTarget == Stance.Crouching;
        _model.SlideDuration = Movement.Settings.SlideMaxDuration;
        _model.Lifeless = Health.Model.IsDead;
        _model.Stance = !Health.Model.IsAlive ? ModelStance.Down
            : Treating ? ModelStance.Treat
            : Movement.Stance switch
            {
                Stance.Crouching => ModelStance.Crouch,
                Stance.Sliding => ModelStance.Slide,
                // Start blending into the lying / upright pose before the clip ends, so the
                // cross-fade overlaps the clip's last part instead of snapping after it.
                Stance.GoingProne => Progress() > ProneBlendStart ? ModelStance.Prone : ModelStance.GoingProne,
                Stance.Prone => ModelStance.Prone,
                Stance.GettingUp when Progress() > GetUpBlendStart => Movement.GetUpTarget == Stance.Crouching ? ModelStance.Crouch : ModelStance.Stand,
                Stance.GettingUp => ModelStance.GettingUp,
                _ => ModelStance.Stand,
            };
    }

    private void DrawSkeleton()
    {
        _skeletonLines.Visible = ShowSkeleton && _model.Skeleton != null;
        if (!_skeletonLines.Visible)
            return;
        var skeleton = _model.Skeleton!;
        _skeletonMesh.ClearSurfaces();
        _skeletonMesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        for (var i = 0; i < skeleton.GetBoneCount(); i++)
        {
            var parent = skeleton.GetBoneParent(i);
            if (parent < 0)
                continue;
            _skeletonMesh.SurfaceAddVertex(skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(parent).Origin);
            _skeletonMesh.SurfaceAddVertex(skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(i).Origin);
        }
        _skeletonMesh.SurfaceEnd();
    }

    /// <summary>
    /// Climb steps up to <see cref="StepHeight"/>: if blocked by something wall-like,
    /// test whether there's room above it and a floor on top, and if so lift onto it.
    /// </summary>
    private void TryStepUp(float dt)
    {
        // Allow a moment of grace: riding over a step's edge briefly isn't "on the floor".
        if (_timeSinceFloor > 0.2f)
            return;
        var horizontal = new Vector3(Velocity.X, 0, Velocity.Z);
        if (horizontal.LengthSquared() < 0.01f)
            return;
        var motion = horizontal * dt;
        var start = GlobalTransform;

        var blocked = _stepBlocked;
        if (!TestMove(start, motion, blocked) || blocked.GetNormal().Y > 0.7f)
            return; // not blocked, or it's a walkable slope

        var raised = start;
        var up = _stepUp;
        raised.Origin += TestMove(start, Vector3.Up * StepHeight, up) ? up.GetTravel() : Vector3.Up * StepHeight;

        // Probe a short way forward (not so far that we hit the *next* step's riser).
        var probe = horizontal.Normalized() * Mathf.Max(motion.Length(), 0.12f);
        if (TestMove(raised, probe))
            return; // something taller than a step

        var over = raised;
        over.Origin += probe;
        var down = _stepDown;
        // The capsule's rounded bottom may land on the step's edge, so accept any upward-facing contact.
        if (!TestMove(over, Vector3.Down * (StepHeight + 0.05f), down) || down.GetNormal().Y < 0.3f)
            return; // nothing to stand on

        var rise = over.Origin.Y + down.GetTravel().Y - start.Origin.Y;
        if (rise <= 0.01f || rise > StepHeight + 0.01f)
            return;
        GlobalPosition += Vector3.Up * rise;
        Velocity = new Vector3(Velocity.X, 0, Velocity.Z);
        _visualStepOffset -= rise;
    }

    private void UpdateAimLaser()
    {
        _laser.Visible = _laserDot.Visible = ShowAimLaser;
        if (!ShowAimLaser)
            return;
        // Straight out of the barrel, wherever the weapon points (low ready, aim...), to the
        // first thing in the way. Red while the real shot (muzzle -> crosshair) would be blocked.
        var from = Weapons?.MuzzlePosition ?? GlobalPosition + Vector3.Up * 1.4f;
        var dir = Weapons?.MuzzleForward ?? -GlobalBasis.Z;
        _laserRay.From = from;
        _laserRay.To = from + dir * 300f;
        _laserRay.CollisionMask = 1 | Muse.Combat.HitBoxRig.HitBoxLayer;
        _laserRay.CollideWithAreas = true;
        _laserRay.Exclude = new Godot.Collections.Array<Rid>(Rigs.Select(b => b.GetRid()));
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(_laserRay);
        var to = hit.Count > 0 ? (Vector3)hit["position"] : _laserRay.To;
        var blocked = Weapons?.BlockedAt != null || Weapons?.Obstructed == true;
        _laserMaterial.AlbedoColor = blocked ? new Color(1f, 0.15f, 0.15f) : new Color(0.75f, 0.2f, 1f);
        // Unit box stretched from the muzzle to the hit point.
        var length = from.DistanceTo(to);
        if (length > 0.01f)
        {
            var basis = Basis.LookingAt(to - from, Vector3.Up);
            basis.Z *= length; // stretch along the beam's own axis
            _laser.GlobalTransform = new Transform3D(basis, (from + to) / 2f);
        }
        _laserDot.GlobalPosition = to;
        // Keep the dot readable at any distance.
        var dotScale = Mathf.Max(1f, CameraRig.DistanceTo(to) * 0.04f);
        _laserDot.Scale = Vector3.One * dotScale;
    }

    private static void SetCastShadowOnly(Node node, bool shadowOnly)
    {
        foreach (var child in node.GetChildren())
        {
            if (child is GeometryInstance3D g)
                g.CastShadow = shadowOnly ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : GeometryInstance3D.ShadowCastingSetting.On;
            SetCastShadowOnly(child, shadowOnly);
        }
    }

    private void UpdateStanceShape(float dt)
    {
        var lying = Lying;
        var upright = Movement.Stance == Stance.GettingUp ? Movement.GetUpTarget : Movement.Stance;
        var targetHeight = lying ? ProneHeight : upright == Stance.Standing ? StandingHeight : CrouchHeight;
        var targetRadius = lying ? ProneRadius : Radius;
        var k = 1f - Mathf.Exp(-20f * dt);
        _capsule.Radius = Mathf.Lerp(_capsule.Radius, targetRadius, k);
        var h = Mathf.Max(Mathf.Lerp(_capsule.Height, targetHeight, k), _capsule.Radius * 2f);
        _capsule.Height = h;
        _collision.Position = Vector3.Up * h / 2f;
        _proneBody.Disabled = !lying;
        // Grey-box capsule squashes; the soldier crouches through animation.
        _capsuleVisual.Scale = new Vector3(_capsule.Radius / Radius, h / StandingHeight, _capsule.Radius / Radius);
    }

    /// <summary>Share of a going-prone / getting-up transition where the model starts blending
    /// into the next pose.</summary>
    public float ProneBlendStart { get; set; } = 0.7f;
    public float GetUpBlendStart { get; set; } = 0.8f;
    private float Progress() => Mathf.Clamp(Movement.StanceTime / Mathf.Max(Movement.TransitionSeconds, 0.01f), 0f, 1f);

    private static string YesNo(bool b) => b ? "yes" : "NO";

    /// <summary>Is there room for the lying body at this heading (nothing within its length)?</summary>
    private bool RoomToLie(float yaw)
    {
        _proneQuery.Transform = new Transform3D(Basis.FromEuler(new Vector3(0, yaw, 0)), GlobalPosition + Vector3.Up * 0.27f);
        _proneQuery.Exclude = new Godot.Collections.Array<Rid> { GetRid() };
        return GetWorld3D().DirectSpaceState.IntersectShape(_proneQuery, 1).Count == 0;
    }

    private void UpdateFacing(bool aiming, float dt)
    {
        Vector3 facing;
        if (aiming)
            facing = CameraRig.FlatForward;
        else if (new Vector2(Velocity.X, Velocity.Z).Length() > 0.3f)
            facing = new Vector3(Velocity.X, 0, Velocity.Z).Normalized();
        else
            return;
        if (Movement.Stance is Stance.GoingProne or Stance.GettingUp)
            return; // no turning while getting down or up
        var targetYaw = Mathf.Atan2(-facing.X, -facing.Z);
        var speed = aiming ? TurnSpeed * 2f : TurnSpeed;
        var prone = Movement.Stance == Stance.Prone;
        if (prone)
            speed = aiming ? ProneTurnSpeed * 2f : ProneTurnSpeed; // lying: turn slowly
        var yaw = Mathf.LerpAngle(Rotation.Y, targetYaw, 1f - Mathf.Exp(-speed * dt));
        // Lying, the body is long: don't swing it into a wall.
        if (prone && !RoomToLie(yaw) && RoomToLie(Rotation.Y))
            return;
        Rotation = new Vector3(0, yaw, 0);
    }

    /// <summary>How hard hits throw the player's aim off (multiplier; 0 = off).</summary>
    public float AimKickScale { get; set; } = 1f;
    /// <summary>The last hit reaction the player felt (tests / debug).</summary>
    public HitReaction? LastReaction { get; private set; }

    /// <summary>Being hit: the body jolts, the camera shakes, the aim is thrown off, the pad
    /// rumbles, and leg hits make you stumble (slow, no sprint) for a moment.</summary>
    private void OnHit(Muse.Combat.HitInfo hit)
    {
        var r = Muse.Combat.BodyReactions.OnHit(_model, Health, hit, playClips: false);
        if (r == null)
            return;
        LastReaction = r;
        var s = r.Strength;
        CameraRig.Shake(r.CameraShake);
        InputDevices.Instance?.Rumble(0.35f + 0.4f * s, 0.3f + 0.7f * s, 0.12f + 0.2f * s);
        if (!Health.Model.IsAlive)
            return;
        var kick = r.AimKickDegrees * AimKickScale;
        CameraRig.AddLook((float)GD.RandRange(-0.6, 0.6) * kick, kick * 0.8f);
        if (r.StumbleSeconds > 0f)
            Movement.Stumble(r.StumbleSeconds);
    }

    private void OnVitalStateChanged(VitalState state)
    {
        if (state == VitalState.Dead)
            Muse.Combat.BodyReactions.OnDied(_model, Health, Velocity);
        else if (_model.Ragdoll is { State: not RagdollModifier.Phase.Off } ragdoll)
            ragdoll.Stop(); // revived
    }

    private void RegisterDebugCommands()
    {
        var r = DebugCommands.Registry;
        var s = Movement.Settings;
        void Add(DebugCommand c) => _debugCommands.Add(r.Register(c));

        Add(DebugCommand.Toggle("Player", "Show movement state", () => ShowDebug, v => ShowDebug = v, "Stance and speed above the player"));
        Add(DebugCommand.Toggle("Player", "Show capsule", () => _capsuleVisual.Visible, v => _capsuleVisual.Visible = v, "Grey-box capsule (the actual collision shape)"));
        Add(DebugCommand.Toggle("Player", "Show soldier model", () => _model.Visible, v => _model.Visible = v));
        Add(DebugCommand.Toggle("Player", "Show skeleton", () => ShowSkeleton, v => ShowSkeleton = v, "Draw the animated bones on top"));
        Add(DebugCommand.Slider("Animation", "Cross-fade time", () => _model.CrossFade, v => _model.CrossFade = v, 0f, 0.6f, 0.02f, "Blend time between standing, crouching and sliding (applies on next scene load)"));
        Add(DebugCommand.Toggle("Animation", "Dynamic duck", () => _model.Duck?.Active ?? false, v => _model.SetDuckEnabled(v), "Bend forward to keep the head under low ceilings"));
        Add(DebugCommand.Slider("Animation", "Duck max bend", () => _model.Duck?.MaxBendDegrees ?? 0f, v => { if (_model.Duck != null) _model.Duck.MaxBendDegrees = v; }, 0f, 90f, 1f));
        Add(DebugCommand.Slider("Animation", "Duck speed", () => _model.Duck?.Sharpness ?? 0f, v => { if (_model.Duck != null) _model.Duck.Sharpness = v; }, 2f, 30f, 1f));
        Add(DebugCommand.Toggle("Animation", "Foot grounding", () => _model.Grounding?.Active ?? false, v => _model.SetGroundingEnabled(v), "Shift the body so the lowest foot touches the ground"));
        Add(DebugCommand.Toggle("Animation", "Leg IK on stairs", () => _model.Grounding?.LegIK ?? false, v => { if (_model.Grounding != null) _model.Grounding.LegIK = v; }, "Bend each leg so planted feet stand on their own step"));
        Add(DebugCommand.Slider("Animation", "Grounding window", () => _model.Grounding?.Window ?? 0f, v => { if (_model.Grounding != null) _model.Grounding.Window = v; }, 0.05f, 1.5f, 0.05f, "Seconds of history used to find foot contact (about one run cycle)"));
        Add(DebugCommand.Slider("Animation", "Max leg twist", () => _model.MaxTwist, v => _model.MaxTwist = v, 0f, 90f, 5f, "How far the legs turn toward sideways movement while aiming (0 = off)"));
        Add(DebugCommand.Slider("Animation", "Leg twist strength", () => _model.TwistStrength, v => _model.TwistStrength = v, 0f, 1f, 0.05f, "Share of the movement angle the legs turn toward (lower = pelvis stays closer to the chest)"));
        Add(DebugCommand.Slider("Animation", "Diagonal leg twist", () => _model.DiagonalTwist, v => _model.DiagonalTwist = v, 0f, 60f, 1f, "With strafe clips: leg turn on diagonals while aiming (degrees)"));
        Add(DebugCommand.Action("Animation", "List loaded clips", () => DebugMenu.Instance?.Log("Clips: " + string.Join(", ", _model.LoadedClips))));
        Add(DebugCommand.Toggle("Player", "Show aim laser", () => ShowAimLaser, v => ShowAimLaser = v, "Line straight out of the weapon's barrel: purple, red while the shot to the crosshair is blocked"));
        Add(DebugCommand.Slider("Movement", "Step height", () => StepHeight, v => StepHeight = v, 0f, 0.6f, 0.05f, "Tallest step climbed automatically"));
        Add(DebugCommand.Action("Player", "Teleport to spawn", () => { GlobalPosition = _spawn; Velocity = Vector3.Zero; }));
        Add(DebugCommand.Slider("Movement", "Run speed", () => s.RunSpeed, v => s.RunSpeed = v, 1f, 8f, 0.1f));
        Add(DebugCommand.Slider("Movement", "Sprint speed", () => s.SprintSpeed, v => s.SprintSpeed = v, 2f, 12f, 0.1f));
        Add(DebugCommand.Slider("Movement", "Stick curve", () => s.AnalogExponent, v => s.AnalogExponent = v, 1f, 3f, 0.1f, "1 = linear, higher = finer control at small tilts"));
        Add(DebugCommand.Slider("Movement", "Slide steering", () => s.SlideSteering, v => s.SlideSteering = v, 0f, 4f, 0.05f));
        Add(DebugCommand.Slider("Movement", "Aim side speed", () => s.AimSideSpeed, v => s.AimSideSpeed = v, 0.4f, 4f, 0.1f, "Top speed side-stepping while aiming"));
        Add(DebugCommand.Slider("Movement", "Aim back speed", () => s.AimBackSpeed, v => s.AimBackSpeed = v, 0.4f, 4f, 0.1f, "Top speed backpedalling while aiming"));
        Add(DebugCommand.Slider("Movement", "Crouch speed", () => s.CrouchSpeed, v => s.CrouchSpeed = v, 0.5f, 4f, 0.1f));
        Add(DebugCommand.Slider("Movement", "Acceleration", () => s.Acceleration, v => s.Acceleration = v, 2f, 60f, 1f));
        Add(DebugCommand.Slider("Movement", "Deceleration", () => s.Deceleration, v => s.Deceleration = v, 2f, 60f, 1f));
        Add(DebugCommand.Slider("Movement", "Turn speed", () => TurnSpeed, v => TurnSpeed = v, 2f, 40f, 1f));
        Add(DebugCommand.Slider("Prone", "Crawl speed", () => s.ProneSpeed, v => s.ProneSpeed = v, 0.2f, 2f, 0.05f));
        Add(DebugCommand.Slider("Prone", "Turn speed while prone", () => ProneTurnSpeed, v => ProneTurnSpeed = v, 0.5f, 12f, 0.5f));
        Add(DebugCommand.Slider("Prone", "Hold time to go prone", () => s.ProneHoldSeconds, v => s.ProneHoldSeconds = v, 0.15f, 1f, 0.05f, "How long Crouch is held to go prone / get up"));
        Add(DebugCommand.Slider("Prone", "Going prone seconds", () => s.GoingProneSeconds, v => s.GoingProneSeconds = v, 0.4f, 2.5f, 0.05f));
        Add(DebugCommand.Slider("Prone", "Getting up seconds", () => s.GetUpSeconds, v => s.GetUpSeconds = v, 0.4f, 2.5f, 0.05f));
        Add(DebugCommand.Slider("Prone", "Getting up to crouch seconds", () => s.GetUpToCrouchSeconds, v => s.GetUpToCrouchSeconds = v, 0.3f, 2f, 0.05f));
        Add(DebugCommand.Slider("Prone", "Blend time", () => _model.ProneCrossFade, v => _model.ProneCrossFade = v, 0f, 1f, 0.05f, "Blend in and out of the going prone / getting up clips"));
        Add(DebugCommand.Slider("Prone", "Blend into lying at", () => ProneBlendStart, v => ProneBlendStart = v, 0.3f, 1f, 0.05f, "Share of going prone after which the lying pose blends in"));
        Add(DebugCommand.Slider("Prone", "Blend into standing at", () => GetUpBlendStart, v => GetUpBlendStart = v, 0.3f, 1f, 0.05f, "Share of getting up after which the standing / crouching pose blends in"));
        Add(DebugCommand.Action("Prone", "Go prone now", () => Movement.ForceStance(Stance.Prone), "Lie down instantly (skips the animation)"));
        Add(DebugCommand.Action("Prone", "Stand up now", () => Movement.ForceStance(Stance.Standing)));
        Add(DebugCommand.Action("Prone", "Show room-to-lie check", () => Muse.Debug.DebugMenu.Instance?.Log($"Room here: lie down {YesNo(RoomToLie(Rotation.Y))}, crouch {YesNo(!_crouchRoom.IsColliding())}, stand {YesNo(!_headroom.IsColliding())}")));
        Add(DebugCommand.Slider("Movement", "Slide start speed", () => s.SlideStartSpeed, v => s.SlideStartSpeed = v, 3f, 14f, 0.1f));
        Add(DebugCommand.Slider("Movement", "Slide friction", () => s.SlideFriction, v => s.SlideFriction = v, 1f, 20f, 0.5f));
        Add(DebugCommand.Slider("Movement", "Slide max duration", () => s.SlideMaxDuration, v => s.SlideMaxDuration = v, 0.2f, 2f, 0.05f));

        var cam = CameraRig;
        Add(DebugCommand.Slider("Camera", "Mouse sensitivity", () => cam.MouseSensitivity, v => cam.MouseSensitivity = v, 0.02f, 0.5f, 0.01f));
        Add(DebugCommand.Slider("Camera", "Stick sensitivity", () => cam.StickSensitivity, v => cam.StickSensitivity = v, 50f, 500f, 10f));
        Add(DebugCommand.Toggle("Camera", "Invert Y", () => cam.InvertY, v => cam.InvertY = v));
        Add(DebugCommand.Slider("Camera", "Distance", () => cam.Distance, v => cam.Distance = v, 1f, 8f, 0.1f));
        Add(DebugCommand.Slider("Camera", "Aim distance", () => cam.AimDistance, v => cam.AimDistance = v, 0.5f, 4f, 0.1f));
        Add(DebugCommand.Slider("Camera", "Shoulder offset", () => cam.ShoulderOffset, v => cam.ShoulderOffset = v, 0f, 1.5f, 0.05f));
        Add(DebugCommand.Action("Camera", "Turn camera 90", () => cam.AddLook(90, 0), "Quick side view (e.g. to inspect feet on stairs)"));
        Add(DebugCommand.Slider("Camera", "Return speed", () => cam.ReturnSpeed, v => cam.ReturnSpeed = v, 1f, 20f, 0.5f, "How fast the camera eases back out after being pushed in by walls/ceilings"));
        Add(DebugCommand.Slider("Camera", "Shoulder swap speed", () => cam.ShoulderSwapSharpness, v => cam.ShoulderSwapSharpness = v, 1f, 20f, 0.5f));
        Add(DebugCommand.Slider("Camera", "Field of view", () => cam.Fov, v => cam.Fov = v, 40f, 100f, 1f));
        Add(DebugCommand.Slider("Camera", "Aim field of view", () => cam.AimFov, v => cam.AimFov = v, 25f, 90f, 1f));
    }
}
