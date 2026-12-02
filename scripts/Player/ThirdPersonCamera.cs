using Godot;
using Muse.Core.Input;
using Muse.InputSystem;

namespace Muse.Player;

/// <summary>
/// Over-the-shoulder camera. Follows a target, orbits with mouse / right
/// stick, zooms in when aiming, swaps shoulders, and never clips through walls
/// (two spring arms: one out to the shoulder, one back from there).
/// Lives at the top level so the character can turn independently.
/// </summary>
public partial class ThirdPersonCamera : Node3D
{
    // Tunables (debug sliders).
    public float MouseSensitivity { get; set; } = 0.12f;   // degrees per pixel
    public float StickSensitivity { get; set; } = 200f;    // degrees per second at full tilt
    public bool InvertY { get; set; }
    public float Distance { get; set; } = 3.2f;
    public float AimDistance { get; set; } = 1.5f;
    public float ShoulderOffset { get; set; } = 0.6f;
    public float AimShoulderOffset { get; set; } = 0.7f;
    public float Fov { get; set; } = 70f;
    public float AimFov { get; set; } = 52f;
    public float StandingHeight { get; set; } = 1.6f;
    public float CrouchHeight { get; set; } = 1.15f;
    public float ZoomSpeed { get; set; } = 10f;
    public float FollowSharpness { get; set; } = 18f;

    public Node3D? Target { get; set; }
    public bool Aiming { get; set; }
    public bool Crouched { get; set; }

    public float Yaw { get; private set; }
    public float Pitch { get; private set; } = -10f;

    /// <summary>Flat forward direction of the camera (for camera-relative movement).</summary>
    public Vector3 FlatForward => new Basis(Vector3.Up, Mathf.DegToRad(Yaw)) * Vector3.Forward;
    public Vector3 FlatRight => new Basis(Vector3.Up, Mathf.DegToRad(Yaw)) * Vector3.Right;
    public Camera3D Camera => _camera;

    private Node3D _pitchPivot = null!;
    private SpringArm3D _shoulderArm = null!;
    private SpringArm3D _backArm = null!;
    private Camera3D _camera = null!;
    private float _side = 1f;       // +1 right shoulder, -1 left
    private float _sideSmoothed = 1f;
    private float _height;

    public override void _Ready()
    {
        TopLevel = true;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;

        _pitchPivot = new Node3D { Name = "PitchPivot" };
        AddChild(_pitchPivot);

        var probe = new SphereShape3D { Radius = 0.2f };
        _shoulderArm = new SpringArm3D
        {
            Name = "ShoulderArm",
            Shape = probe,
            CollisionMask = 1,
            SpringLength = ShoulderOffset,
            Margin = 0.05f,
            RotationDegrees = new Vector3(0, 90, 0), // cast toward +X (right)
        };
        _pitchPivot.AddChild(_shoulderArm);

        _backArm = new SpringArm3D
        {
            Name = "BackArm",
            Shape = probe,
            CollisionMask = 1,
            SpringLength = Distance,
            Margin = 0.1f,
            RotationDegrees = new Vector3(0, -90, 0), // back to pivot orientation, cast backward (+Z)
        };
        _shoulderArm.AddChild(_backArm);

        _camera = new Camera3D { Name = "Camera", Fov = Fov, Current = true };
        _backArm.AddChild(_camera);

        if (Target != null)
        {
            Yaw = Target.GlobalRotationDegrees.Y;
            _height = StandingHeight;
            GlobalPosition = Target.GlobalPosition + Vector3.Up * _height;
        }
    }

    public float ShoulderSwapSharpness { get; set; } = 6f;

    // _Input, not _UnhandledInput: with the cursor captured at screen centre,
    // any UI under it (e.g. the crosshair) would otherwise swallow mouse motion.
    public override void _Input(InputEvent e)
    {
        if (e is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            var sens = MouseSensitivity * (Aiming ? 0.7f : 1f);
            Rotate(-motion.Relative.X * sens, -motion.Relative.Y * sens * (InvertY ? -1 : 1));
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed(GameActions.SwapShoulder))
        {
            _side = -_side;
        }
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;

        // Right stick look with a response curve: precise small movements, fast big ones.
        var stick = Input.GetVector(GameActions.LookLeft, GameActions.LookRight, GameActions.LookUp, GameActions.LookDown);
        if (stick != Vector2.Zero)
        {
            var curved = stick.Normalized() * Mathf.Pow(stick.Length(), 2f);
            var sens = StickSensitivity * (Aiming ? 0.55f : 1f) * dt;
            Rotate(-curved.X * sens, -curved.Y * sens * (InvertY ? -1 : 1));
        }

        if (Target != null)
        {
            var targetHeight = Crouched ? CrouchHeight : StandingHeight;
            _height = Mathf.Lerp(_height, targetHeight, 1f - Mathf.Exp(-10f * dt));
            var targetPos = Target.GetGlobalTransformInterpolated().Origin + Vector3.Up * _height;
            GlobalPosition = GlobalPosition.Lerp(targetPos, 1f - Mathf.Exp(-FollowSharpness * dt));
        }

        Rotation = new Vector3(0, Mathf.DegToRad(Yaw), 0);
        _pitchPivot.Rotation = new Vector3(Mathf.DegToRad(Pitch), 0, 0);

        var t = 1f - Mathf.Exp(-ZoomSpeed * dt);
        _sideSmoothed = Mathf.Lerp(_sideSmoothed, _side, 1f - Mathf.Exp(-ShoulderSwapSharpness * dt));
        var shoulder = Aiming ? AimShoulderOffset : ShoulderOffset;
        // Negative length isn't allowed, so flip the arm's direction for the left shoulder.
        _shoulderArm.RotationDegrees = new Vector3(0, _sideSmoothed >= 0 ? 90 : -90, 0);
        _backArm.RotationDegrees = new Vector3(0, _sideSmoothed >= 0 ? -90 : 90, 0);
        _shoulderArm.SpringLength = shoulder * Mathf.Abs(_sideSmoothed);
        _backArm.SpringLength = Mathf.Lerp(_backArm.SpringLength, Aiming ? AimDistance : Distance, t);
        _camera.Fov = Mathf.Lerp(_camera.Fov, Aiming ? AimFov : Fov, t);
    }

    /// <summary>Distance from the camera to a point (e.g. to hide the character when too close).</summary>
    public float DistanceTo(Vector3 point) => _camera.GlobalPosition.DistanceTo(point);

    /// <summary>Point in the world under the screen centre (for aiming), up to maxDistance.</summary>
    public Vector3 AimPoint(float maxDistance = 200f, uint mask = 1)
    {
        var from = _camera.GlobalPosition;
        var to = from - _camera.GlobalBasis.Z * maxDistance;
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, mask));
        return hit.Count > 0 ? (Vector3)hit["position"] : to;
    }

    private void Rotate(float yawDegrees, float pitchDegrees)
    {
        Yaw = Mathf.Wrap(Yaw + yawDegrees, -180f, 180f);
        Pitch = Mathf.Clamp(Pitch + pitchDegrees, -70f, 60f);
    }
}
