using Godot;

namespace Muse.Characters;

/// <summary>
/// Procedural duck: after the animation is applied, checks the space above the
/// character's head and, if a ceiling is too low, bends the upper body forward
/// at the spine just enough to keep the head under it (then eases back up).
/// Works for any low geometry (tunnels, doorways, vehicle roofs), not just one level.
/// Must be a child of the Skeleton3D.
/// </summary>
public partial class HeadClearanceModifier : SkeletonModifier3D
{
    public string BendBone { get; set; } = "Spine";
    public string HeadTopBone { get; set; } = "head_end";
    public string RootBone { get; set; } = "Hips";
    public float Margin { get; set; } = 0.06f;          // gap kept under the ceiling (m)
    public float MaxBendDegrees { get; set; } = 65f;
    public float Sharpness { get; set; } = 14f;          // how fast it ducks / straightens
    public uint CeilingMask { get; set; } = 1;

    /// <summary>Current bend in degrees (for debug display).</summary>
    public float BendDegrees { get; private set; }

    /// <summary>World-space height of the top of the head after ducking (for tests).</summary>
    public float HeadTopY { get; private set; }

    private int _bend = -1, _head = -1, _root = -1;
    private readonly PhysicsRayQueryParameters3D _ray = new();

    public override void _ProcessModificationWithDelta(double delta)
    {
        var skeleton = GetSkeleton();
        if (skeleton == null)
            return;
        if (_bend < 0)
        {
            _bend = skeleton.FindBone(BendBone);
            _head = skeleton.FindBone(HeadTopBone);
            _root = skeleton.FindBone(RootBone);
            if (_bend < 0 || _head < 0 || _root < 0)
                return;
        }

        var toWorld = skeleton.GlobalTransform;
        var bendPose = skeleton.GetBoneGlobalPose(_bend);
        var pivot = toWorld * bendPose.Origin;
        var head = toWorld * skeleton.GetBoneGlobalPose(_head).Origin;

        // Ceiling above the head (ray from the waist straight up through the head's position).
        _ray.From = new Vector3(head.X, pivot.Y, head.Z);
        _ray.To = _ray.From + Vector3.Up * 2.5f;
        _ray.CollisionMask = CeilingMask;
        var hit = skeleton.GetWorld3D().DirectSpaceState.IntersectRay(_ray);

        var target = 0f;
        if (hit.Count > 0)
        {
            var ceiling = ((Vector3)hit["position"]).Y - Margin;
            var length = pivot.DistanceTo(head);
            var currentRise = head.Y - pivot.Y;
            var allowedRise = ceiling - pivot.Y;
            if (allowedRise < currentRise && length > 0.01f)
            {
                // Angle from vertical of the spine->head line now, and the angle that fits.
                var now = Mathf.Acos(Mathf.Clamp(currentRise / length, -1f, 1f));
                var needed = Mathf.Acos(Mathf.Clamp(allowedRise / length, -1f, 1f));
                target = Mathf.RadToDeg(needed - now);
            }
        }
        target = Mathf.Clamp(target, 0f, MaxBendDegrees);
        // Duck fast, straighten gently.
        var rate = target > BendDegrees ? Sharpness * 1.5f : Sharpness;
        BendDegrees = Mathf.Lerp(BendDegrees, target, 1f - Mathf.Exp(-rate * (float)delta));

        if (BendDegrees > 0.05f)
        {
            // Bend forward about the character's right axis (in skeleton space).
            var forward = (head - pivot) with { Y = 0 };
            var facing = forward.LengthSquared() > 1e-4f
                ? forward.Normalized()
                : -(toWorld.Basis * skeleton.GetBoneGlobalPose(_root).Basis.Z).Normalized() with { Y = 0 };
            var rightWorld = Vector3.Up.Cross(facing).Normalized();
            var rightSkel = (toWorld.Basis.Inverse() * rightWorld).Normalized();
            // Positive rotation about (up x facing) tips "up" toward "facing", i.e. forward.
            var rotation = new Quaternion(rightSkel, Mathf.DegToRad(BendDegrees));

            // New global rotation for the bend bone, converted back to its local pose.
            var parent = skeleton.GetBoneParent(_bend);
            var parentGlobal = parent >= 0 ? skeleton.GetBoneGlobalPose(parent).Basis.GetRotationQuaternion() : Quaternion.Identity;
            var newGlobal = rotation * bendPose.Basis.GetRotationQuaternion();
            skeleton.SetBonePoseRotation(_bend, (parentGlobal.Inverse() * newGlobal).Normalized());
        }

        HeadTopY = (skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(_head).Origin).Y;
    }
}
