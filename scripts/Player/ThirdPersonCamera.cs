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
    public float CrouchHeight { get; set; } = 1.0f;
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

    /// <summary>Radius of the camera's collision probe (keeps the lens away from walls).</summary>
    public float ProbeRadius { get; set; } = 0.15f;
    /// <summary>How fast the camera moves back out after an obstacle clears.</summary>
    public float ReturnSpeed { get; set; } = 5f;
    /// <summary>How fast it moves in when slightly blocked: quick, but not instant, so it doesn't jitter
    /// against walls. Safe because the probe keeps a margin larger than the lens's near plane.</summary>
    public float PushInSpeed { get; set; } = 30f;

    /// <summary>Current camera distance behind the shoulder (after collision).</summary>
    public float BackLength => _backLength;

    private Camera3D _camera = null!;
    private float _side = 1f;       // +1 right shoulder, -1 left
    private float _sideSmoothed = 1f;
    private float _height;
    private float _shoulderLength;
    private float _backLength;
    private float _distanceSmoothed;
    private SphereShape3D _probe = null!;

    public override void _Ready()
    {
        TopLevel = true;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        _probe = new SphereShape3D { Radius = ProbeRadius };
        _camera = new Camera3D { Name = "Camera", Fov = Fov, Current = true, Near = 0.05f, TopLevel = true };
        AddChild(_camera);
        _distanceSmoothed = Distance;
        _backLength = Distance;
        _shoulderLength = ShoulderOffset;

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
            _side = -_side;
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
            // Horizontally locked to the character (a trailing pivot could end up
            // inside a wall the character backs into); only height is smoothed.
            var targetHeight = Crouched ? CrouchHeight : StandingHeight;
            _height = Mathf.Lerp(_height, targetHeight, 1f - Mathf.Exp(-10f * dt));
            GlobalPosition = Target.GetGlobalTransformInterpolated().Origin + Vector3.Up * _height;
        }

        var basis = Basis.FromEuler(new Vector3(Mathf.DegToRad(Pitch), Mathf.DegToRad(Yaw), 0));
        Rotation = new Vector3(0, Mathf.DegToRad(Yaw), 0);

        var t = 1f - Mathf.Exp(-ZoomSpeed * dt);
        _sideSmoothed = Mathf.Lerp(_sideSmoothed, _side, 1f - Mathf.Exp(-ShoulderSwapSharpness * dt));
        _distanceSmoothed = Mathf.Lerp(_distanceSmoothed, Aiming ? AimDistance : Distance, t);
        _camera.Fov = Mathf.Lerp(_camera.Fov, Aiming ? AimFov : Fov, t);

        // 1) out to the shoulder, 2) back from the shoulder. Each leg is swept with a
        // sphere; the camera snaps in instantly when blocked and eases back out, so
        // grazing a ceiling or doorframe doesn't make it jitter.
        var pivot = GlobalPosition;
        var shoulderDir = basis.X * Mathf.Sign(_sideSmoothed == 0 ? 1 : _sideSmoothed);
        var shoulderWanted = (Aiming ? AimShoulderOffset : ShoulderOffset) * Mathf.Abs(_sideSmoothed);
        _shoulderLength = Approach(_shoulderLength, Sweep(pivot, shoulderDir, shoulderWanted), dt);
        var shoulder = pivot + shoulderDir * _shoulderLength;

        var back = basis.Z; // camera looks along -Z, so +Z is behind
        _backLength = Approach(_backLength, Sweep(shoulder, back, _distanceSmoothed), dt);
        _camera.GlobalTransform = new Transform3D(basis, shoulder + back * _backLength);
    }

    /// <summary>Free distance along a direction before the probe sphere would touch the world.</summary>
    private float Sweep(Vector3 from, Vector3 direction, float length)
    {
        if (length <= 0.001f)
            return 0f;
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = _probe,
            Transform = new Transform3D(Basis.Identity, from),
            Motion = direction * length,
            CollisionMask = 1,
        };
        var space = GetWorld3D().DirectSpaceState;
        var result = space.CastMotion(query);
        // [safe, unsafe] fractions; 1 = unobstructed.
        return result.Length > 0 ? Mathf.Clamp(result[0], 0f, 1f) * length : length;
    }

    private float Approach(float current, float allowed, float dt)
    {
        // Ignore sub-centimetre wobble in the collision result (the main source of jitter).
        if (Mathf.Abs(allowed - current) < 0.01f)
            return current;
        if (allowed > current)
            return Mathf.Lerp(current, allowed, 1f - Mathf.Exp(-ReturnSpeed * dt));
        // Deep intrusions (beyond the probe's safety margin) still snap immediately.
        if (current - allowed > ProbeRadius * 0.6f)
            return allowed;
        return Mathf.Lerp(current, allowed, 1f - Mathf.Exp(-PushInSpeed * dt));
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

    /// <summary>Turn the camera (degrees). Used by look input, tests and scripted sequences.</summary>
    public void AddLook(float yawDegrees, float pitchDegrees) => Rotate(yawDegrees, pitchDegrees);

    private void Rotate(float yawDegrees, float pitchDegrees)
    {
        Yaw = Mathf.Wrap(Yaw + yawDegrees, -180f, 180f);
        Pitch = Mathf.Clamp(Pitch + pitchDegrees, -70f, 60f);
    }
}
