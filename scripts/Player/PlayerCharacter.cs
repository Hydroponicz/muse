using System;
using System.Collections.Generic;
using Godot;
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
    public const float Radius = 0.35f;

    public MovementModel Movement { get; } = new(new MovementSettings());
    public ThirdPersonCamera CameraRig { get; private set; } = null!;
    public float TurnSpeed { get; set; } = 12f; // rad/s toward movement direction
    public bool ShowDebug { get; set; }

    private CollisionShape3D _collision = null!;
    private CapsuleShape3D _capsule = null!;
    private Node3D _visual = null!;
    private ShapeCast3D _headroom = null!;
    private Label3D _debugLabel = null!;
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
        var body = new MeshInstance3D
        {
            Mesh = new CapsuleMesh { Radius = Radius, Height = StandingHeight },
            Position = Vector3.Up * StandingHeight / 2f,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.32f, 0.4f) },
        };
        body.Name = "Body";
        _visual.AddChild(body);
        var nose = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.18f, 0.1f, 0.25f) },
            Position = new Vector3(0, 1.55f, -0.32f),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.75f, 0.25f) },
        };
        _visual.AddChild(nose);

        // Is there room to stand up?
        _headroom = new ShapeCast3D
        {
            Shape = new SphereShape3D { Radius = Radius * 0.9f },
            Position = Vector3.Up * (CrouchHeight - Radius),
            TargetPosition = Vector3.Up * (StandingHeight - CrouchHeight),
            CollisionMask = 1,
            Enabled = true,
        };
        AddChild(_headroom);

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
        var aiming = Input.IsActionPressed(GameActions.Aim);

        var stick = Input.GetVector(GameActions.MoveLeft, GameActions.MoveRight, GameActions.MoveForward, GameActions.MoveBack);
        var world = CameraRig.FlatRight * stick.X - CameraRig.FlatForward * stick.Y;

        Movement.SprintMode = InputDevices.Instance.ActiveFamily.IsGamepad() ? SprintMode.Toggle : SprintMode.Hold;
        Movement.SyncVelocity(new Vec2(Velocity.X, Velocity.Z));
        Movement.Step(new MoveInput
        {
            Direction = new Vec2(world.X, world.Z),
            SprintHeld = Input.IsActionPressed(GameActions.Sprint),
            SprintPressed = Input.IsActionJustPressed(GameActions.Sprint),
            CrouchPressed = Input.IsActionJustPressed(GameActions.Crouch),
            Aiming = aiming,
            CanStand = !_headroom.IsColliding(),
        }, dt);

        var v = Movement.Velocity;
        var vertical = IsOnFloor() ? 0f : Velocity.Y - _gravity * dt;
        Velocity = new Vector3(v.X, vertical, v.Y);
        MoveAndSlide();

        UpdateStanceShape(dt);
        UpdateFacing(aiming, dt);

        CameraRig.Aiming = aiming;
        CameraRig.Crouched = Movement.Stance != Stance.Standing;

        if (_debugLabel.Visible = ShowDebug)
            _debugLabel.Text = $"{Movement.Stance}{(Movement.IsSprinting ? " · Sprint" : "")}{(aiming ? " · Aim" : "")}\n{Movement.Speed:0.0} m/s";
    }

    private void UpdateStanceShape(float dt)
    {
        var targetHeight = Movement.Stance == Stance.Standing ? StandingHeight : CrouchHeight;
        var h = Mathf.Lerp(_capsule.Height, targetHeight, 1f - Mathf.Exp(-20f * dt));
        _capsule.Height = h;
        _collision.Position = Vector3.Up * h / 2f;
        // Placeholder visual: squash the capsule. Replaced by animation later.
        _visual.Scale = new Vector3(1, h / StandingHeight, 1);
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
        var targetYaw = Mathf.Atan2(-facing.X, -facing.Z);
        var speed = aiming ? TurnSpeed * 2f : TurnSpeed;
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, targetYaw, 1f - Mathf.Exp(-speed * dt)), 0);
    }

    private void RegisterDebugCommands()
    {
        var r = DebugCommands.Registry;
        var s = Movement.Settings;
        void Add(DebugCommand c) => _debugCommands.Add(r.Register(c));

        Add(DebugCommand.Toggle("Player", "Show movement state", () => ShowDebug, v => ShowDebug = v, "Stance and speed above the player"));
        Add(DebugCommand.Action("Player", "Teleport to spawn", () => { GlobalPosition = _spawn; Velocity = Vector3.Zero; }));
        Add(DebugCommand.Slider("Movement", "Walk speed", () => s.WalkSpeed, v => s.WalkSpeed = v, 0.5f, 4f, 0.1f));
        Add(DebugCommand.Slider("Movement", "Run speed", () => s.RunSpeed, v => s.RunSpeed = v, 1f, 8f, 0.1f));
        Add(DebugCommand.Slider("Movement", "Sprint speed", () => s.SprintSpeed, v => s.SprintSpeed = v, 2f, 12f, 0.1f));
        Add(DebugCommand.Slider("Movement", "Crouch speed", () => s.CrouchSpeed, v => s.CrouchSpeed = v, 0.5f, 4f, 0.1f));
        Add(DebugCommand.Slider("Movement", "Acceleration", () => s.Acceleration, v => s.Acceleration = v, 2f, 60f, 1f));
        Add(DebugCommand.Slider("Movement", "Deceleration", () => s.Deceleration, v => s.Deceleration = v, 2f, 60f, 1f));
        Add(DebugCommand.Slider("Movement", "Turn speed", () => TurnSpeed, v => TurnSpeed = v, 2f, 40f, 1f));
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
        Add(DebugCommand.Slider("Camera", "Field of view", () => cam.Fov, v => cam.Fov = v, 40f, 100f, 1f));
        Add(DebugCommand.Slider("Camera", "Aim field of view", () => cam.AimFov, v => cam.AimFov = v, 25f, 90f, 1f));
    }
}
