using Godot;

namespace Muse.Characters;

/// <summary>
/// Lower-body twist for moving while aiming: the hips (and so the legs) turn toward
/// the movement direction, and the spine counter-rotates so the chest and head keep
/// facing the aim. Lets the clean forward walk / backpedal clips cover sideways and
/// diagonal movement with feet that match the ground. Runs before the other modifiers.
/// </summary>
public partial class LowerBodyTwistModifier : SkeletonModifier3D
{
    public string HipsBone { get; set; } = "Hips";
    /// <summary>Spine bones (lowest first) and how much of the counter-twist each takes (sums to 1).</summary>
    public (string Bone, float Share)[] Spine { get; set; } = { ("Spine02", 0.45f), ("Spine01", 0.35f), ("Spine", 0.2f) };

    /// <summary>Wanted leg yaw in degrees (+ = legs turned to the character's left).</summary>
    public float TargetYaw { get; set; }
    public float Sharpness { get; set; } = 10f;
    public float YawDegrees { get; private set; }

    private int _hips = -1;
    private int[] _spine = null!;

    public override void _ProcessModificationWithDelta(double delta)
    {
        var skeleton = GetSkeleton();
        if (skeleton == null)
            return;
        if (_hips < 0)
        {
            _hips = skeleton.FindBone(HipsBone);
            _spine = new int[Spine.Length];
            for (var i = 0; i < Spine.Length; i++)
                _spine[i] = skeleton.FindBone(Spine[i].Bone);
            if (_hips < 0)
                return;
        }
        YawDegrees = Mathf.Lerp(YawDegrees, TargetYaw, 1f - Mathf.Exp(-Sharpness * (float)delta));
        if (Mathf.Abs(YawDegrees) < 0.1f)
            return;

        // "Up" in skeleton space (the skeleton may be scaled/rotated under the model root).
        var up = (skeleton.GlobalTransform.Basis.Inverse() * Vector3.Up).Normalized();
        Turn(skeleton, _hips, up, YawDegrees);
        for (var i = 0; i < _spine.Length; i++)
            if (_spine[i] >= 0)
                Turn(skeleton, _spine[i], up, -YawDegrees * Spine[i].Share);
    }

    private static void Turn(Skeleton3D skeleton, int bone, Vector3 axis, float degrees)
    {
        var global = skeleton.GetBoneGlobalPose(bone).Basis.GetRotationQuaternion();
        var parent = skeleton.GetBoneParent(bone);
        var parentRot = parent >= 0 ? skeleton.GetBoneGlobalPose(parent).Basis.GetRotationQuaternion() : Quaternion.Identity;
        var turned = new Quaternion(axis, Mathf.DegToRad(degrees)) * global;
        skeleton.SetBonePoseRotation(bone, (parentRot.Inverse() * turned).Normalized());
    }
}
