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
    public float ProneHeight { get; set; } = 0.6f;
    public float ZoomSpeed { get; set; } = 10f;
    public float FollowSharpness { get; set; } = 18f;

    public Node3D? Target { get; set; }
    public bool Aiming { get; set; }
    public bool Crouched { get; set; }
    public bool Prone { get; set; }

    public float Yaw { get; private set; }
    public float Pitch { get; private set; } = -10f;

    /// <summary>Flat forward direction of the camera (for camera-relative movement).</summary>
    public Vector3 FlatForward => new Basis(Vector3.Up, Mathf.DegToRad(Yaw)) * Vector3.Forward;
    public Vector3 FlatRight => new Basis(Vector3.Up, Mathf.DegToRad(Yaw)) * Vector3.Right;
    public Camera3D Camera => _camera;

    /// <summary>Radius of the camera's collision probe (keeps the lens away from walls).</summary>
    public float ProbeRadius { get; set; } = 0.2f;

    /// <summary>Minimum gap kept between the lens and a wall by the final safety check.</summary>
    public const float MinWallClearance = 0.12f;
    /// <summary>How fast the camera moves back out after an obstacle clears.</summary>
    public float ReturnSpeed { get; set; } = 5f;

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
    private SphereShape3D _backProbe = null!;
    // Reused every frame (allocating new query objects per frame creates garbage).
    private readonly PhysicsShapeQueryParameters3D _sweepQuery = new() { CollisionMask = 1 };
    private readonly PhysicsRayQueryParameters3D _rayQuery = new();
    // The second (backward) sweep uses a slightly smaller sphere so it can never start
    // already touching a wall (a sweep ignores walls it starts inside).
    private float BackProbeRadius => ProbeRadius - 0.03f;

    public override void _Ready()
    {
        TopLevel = true;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        _probe = new SphereShape3D { Radius = ProbeRadius };
        _backProbe = new SphereShape3D { Radius = BackProbeRadius };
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
            var targetHeight = Prone ? ProneHeight : Crouched ? CrouchHeight : StandingHeight;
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
        // The shoulder leg must always keep its full margin (it's where the second sweep starts,
        // and a sweep that starts touching a wall ignores that wall), so it snaps in, eases out.
        _shoulderLength = Approach(_shoulderLength, Sweep(pivot, shoulderDir, shoulderWanted), dt);
        var shoulder = pivot + shoulderDir * _shoulderLength;

        var back = basis.Z; // camera looks along -Z, so +Z is behind
        _backLength = Approach(_backLength, Sweep(shoulder, back, _distanceSmoothed, _backProbe), dt);
        var lens = shoulder + back * _backLength;

        // Final safety net: nothing solid may sit between the character and the lens.
        // If anything does (any edge case the sweeps missed), put the lens in front of it.
        var space = GetWorld3D().DirectSpaceState;
        var hit = space.IntersectRay(Ray(pivot, lens, 1));
        if (hit.Count > 0)
        {
            var hitPoint = (Vector3)hit["position"];
            var toLens = lens - pivot;
            var safe = Mathf.Max(0f, pivot.DistanceTo(hitPoint) - MinWallClearance);
            lens = pivot + toLens.Normalized() * safe;
        }
        _camera.GlobalTransform = new Transform3D(ApplyShake(basis, (float)GetProcessDeltaTime()), lens);
    }

    /// <summary>Shake strength multiplier (debug; 0 = off).</summary>
    public float ShakeScale { get; set; } = 1f;
    /// <summary>Largest shake rotation at full strength (degrees).</summary>
    public float ShakeDegrees { get; set; } = 2.2f;
    private float _shake, _shakeTime;
    public float CurrentShake => _shake;

    /// <summary>Kick the camera (0..1; adds up, decays in about half a second). Rotation only,
    /// so the lens never moves into walls.</summary>
    public void Shake(float amount) => _shake = Mathf.Clamp(_shake + amount * ShakeScale, 0f, 1f);

    private Basis ApplyShake(Basis basis, float dt)
    {
        if (_shake <= 0.001f)
        {
            _shake = 0f;
            return basis;
        }
        _shakeTime += dt;
        var t = _shakeTime * 31f;
        var a = Mathf.DegToRad(ShakeDegrees) * _shake * _shake;
        var pitch = (Mathf.Sin(t) + 0.5f * Mathf.Sin(t * 2.3f + 1f)) / 1.5f * a;
        var yaw = (Mathf.Sin(t * 1.3f + 2f) + 0.5f * Mathf.Sin(t * 2.9f)) / 1.5f * a;
        var roll = Mathf.Sin(t * 0.9f + 4f) * a * 0.6f;
        _shake = Mathf.MoveToward(_shake, 0f, dt * 2f);
        return basis * Basis.FromEuler(new Vector3(pitch, yaw, roll));
    }

    /// <summary>Free distance along a direction before the probe sphere would touch the world.</summary>
    private float Sweep(Vector3 from, Vector3 direction, float length, Shape3D? shape = null)
    {
        if (length <= 0.001f)
            return 0f;
        _sweepQuery.Shape = shape ?? _probe;
        _sweepQuery.Transform = new Transform3D(Basis.Identity, from);
        _sweepQuery.Motion = direction * length;
        var result = GetWorld3D().DirectSpaceState.CastMotion(_sweepQuery);
        // [safe, unsafe] fractions; 1 = unobstructed.
        return result.Length > 0 ? Mathf.Clamp(result[0], 0f, 1f) * length : length;
    }

    /// <summary>Snaps in instantly when blocked (never clips), eases back out when clear.</summary>
    private float Approach(float current, float allowed, float dt) =>
        allowed <= current ? allowed : Mathf.Lerp(current, allowed, 1f - Mathf.Exp(-ReturnSpeed * dt));

    /// <summary>Distance from the camera to a point (e.g. to hide the character when too close).</summary>
    public float DistanceTo(Vector3 point) => _camera.GlobalPosition.DistanceTo(point);

    /// <summary>Point in the world under the screen centre (for aiming), up to maxDistance.</summary>
    public Vector3 AimPoint(float maxDistance = 200f, uint mask = 1, Godot.Collections.Array<Rid>? exclude = null)
    {
        var from = _camera.GlobalPosition;
        var to = from - _camera.GlobalBasis.Z * maxDistance;
        var q = Ray(from, to, mask);
        q.CollideWithAreas = true; // hitboxes are areas
        q.Exclude = exclude ?? new Godot.Collections.Array<Rid>();
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        q.CollideWithAreas = false;
        q.Exclude = new Godot.Collections.Array<Rid>();
        return hit.Count > 0 ? (Vector3)hit["position"] : to;
    }

    private PhysicsRayQueryParameters3D Ray(Vector3 from, Vector3 to, uint mask)
    {
        _rayQuery.From = from;
        _rayQuery.To = to;
        _rayQuery.CollisionMask = mask;
        return _rayQuery;
    }

    /// <summary>Turn the camera (degrees). Used by look input, tests and scripted sequences.</summary>
    public void AddLook(float yawDegrees, float pitchDegrees) => Rotate(yawDegrees, pitchDegrees);

    private void Rotate(float yawDegrees, float pitchDegrees)
    {
        Yaw = Mathf.Wrap(Yaw + yawDegrees, -180f, 180f);
        Pitch = Mathf.Clamp(Pitch + pitchDegrees, -70f, 60f);
    }
}
