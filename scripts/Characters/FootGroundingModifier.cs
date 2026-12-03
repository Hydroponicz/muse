using System;
using Godot;

namespace Muse.Characters;

/// <summary>
/// Foot placement, applied after the animation each frame:
/// 1. Grounding: shifts the body so the feet touch the ground (fixes clips that
///    float or sink; uses the lowest point over about one stride so running's
///    airborne moments don't drag the body down).
/// 2. Uneven ground (stairs, kerbs): lowers the body so the foot over lower ground
///    can reach it, then bends the other leg (two-bone IK: hip + knee) so that foot
///    stands on its higher step. Only planted feet are adjusted; a swinging foot
///    keeps its animation.
/// Must be a child of the Skeleton3D and run before other modifiers.
/// </summary>
public partial class FootGroundingModifier : SkeletonModifier3D
{
    public string RootBone { get; set; } = "Hips";
    public string[] UpperLegBones { get; set; } = { "LeftUpLeg", "RightUpLeg" };
    public string[] LowerLegBones { get; set; } = { "LeftLeg", "RightLeg" };
    public string[] HeelBones { get; set; } = { "LeftFoot", "RightFoot" };
    public string[] ToeBones { get; set; } = { "LeftToeBase", "RightToeBase" };

    /// <summary>How far down to look for ground (m). Beyond this = airborne, no correction.</summary>
    public float MaxReach { get; set; } = 0.5f;
    /// <summary>Largest body shift allowed (m).</summary>
    public float MaxShift { get; set; } = 0.4f;
    /// <summary>Recent-history window (s) for the animation float/sink correction; about one stride.</summary>
    public float Window { get; set; } = 0.5f;
    public float Sharpness { get; set; } = 12f;
    public uint GroundMask { get; set; } = 1;
    /// <summary>Per-foot leg IK on uneven ground (stairs).</summary>
    public bool LegIK { get; set; } = true;
    /// <summary>A foot counts as planted when its sole is within this height of the ground after
    /// the body correction (m). Feet this close get pulled down and held (foot locking), so
    /// clips with brief or missing contact still show a proper footfall each step.</summary>
    public float PlantedHeight { get; set; } = 0.1f;
    /// <summary>How fast a planted foot is pulled onto the ground (higher = snappier contact).</summary>
    public float PlantSharpness { get; set; } = 45f;

    /// <summary>Current vertical correction applied to the body (m, + = raised).</summary>
    public float Shift { get; private set; }
    /// <summary>Gap between the lowest sole and the ground after correction (m), for tests.</summary>
    public float Gap { get; private set; }
    /// <summary>Per foot: gap between sole and the ground under it after IK (m; +inf if no ground found),
    /// and how planted it is (0..1).</summary>
    public float[] FootGap { get; } = new float[2];
    public float[] FootPlanted { get; } = new float[2];
    /// <summary>World positions of the toes after all foot placement this frame (for tests/debug;
    /// reading bone poses outside a modifier returns the un-animated pose).</summary>
    public Vector3[] ToeWorld { get; } = new Vector3[2];

    private int _root = -1;
    private int[] _upper = null!, _lower = null!, _heels = null!, _toes = null!;
    private float[] _heelSole = null!, _toeSole = null!;
    private readonly float[] _lift = new float[2];
    private readonly PhysicsRayQueryParameters3D _ray = new();
    private readonly float[] _history = new float[64];
    private readonly float[] _historyTime = new float[64];
    private int _historyCount, _historyHead;
    private float _time, _terrainShift, _animShift;

    public override void _ProcessModificationWithDelta(double delta)
    {
        var skeleton = GetSkeleton();
        if (skeleton == null || !Init(skeleton))
            return;
        var dt = (float)delta;
        _time += dt;
        var toWorld = skeleton.GlobalTransform;
        var floorY = (skeleton.GetParent()?.GetParent() as Node3D)?.GlobalPosition.Y ?? toWorld.Origin.Y; // character's feet plane

        // Per foot: animated sole height (world) and the ground under it.
        Span<float> sole = stackalloc float[2];
        Span<float> ground = stackalloc float[2];
        Span<bool> hasGround = stackalloc bool[2];
        var lowestGap = float.MaxValue;
        for (var f = 0; f < 2; f++)
        {
            var heel = toWorld * skeleton.GetBoneGlobalPose(_heels[f]).Origin;
            var toe = toWorld * skeleton.GetBoneGlobalPose(_toes[f]).Origin;
            sole[f] = Mathf.Min(heel.Y - _heelSole[f], toe.Y - _toeSole[f]);
            var probe = (heel + toe) / 2f;
            hasGround[f] = GroundUnder(skeleton, probe, sole[f], out ground[f]);
            if (hasGround[f])
                lowestGap = Mathf.Min(lowestGap, sole[f] - ground[f]);
        }

        // 1) Animation float/sink correction, measured against the character's own floor.
        var floorGap = Mathf.Min(sole[0], sole[1]) - floorY;
        float animFix;
        if (lowestGap == float.MaxValue || lowestGap > MaxReach)
        {
            animFix = 0f;
            _historyCount = 0;
        }
        else
        {
            Push(floorGap);
            animFix = -WindowMin();
        }

        // Planted = the foot is near the character's own floor in the (float/sink-corrected)
        // animation. Judged against the character's floor, not the terrain, so it works on
        // stairs before the body has been lowered onto the lower step.
        for (var f = 0; f < 2; f++)
        {
            var animHeight = sole[f] + _animShift - floorY;
            FootPlanted[f] = 1f - Mathf.SmoothStep(PlantedHeight * 0.5f, PlantedHeight, animHeight);
        }

        // 2) Terrain: drop the body to the lowest planted foot's ground (never raise:
        //    the capsule already climbs steps). The other foot is lifted by IK.
        var terrain = 0f;
        if (LegIK)
            for (var f = 0; f < 2; f++)
                if (hasGround[f] && FootPlanted[f] > 0.5f)
                    terrain = Mathf.Min(terrain, ground[f] - floorY);
        _terrainShift = Mathf.Lerp(_terrainShift, terrain, 1f - Mathf.Exp(-Sharpness * dt));

        _animShift = Mathf.Lerp(_animShift, Mathf.Clamp(animFix, -0.12f, 0.12f), 1f - Mathf.Exp(-Sharpness * dt));
        var target = _animShift + _terrainShift;
        Shift = Mathf.Lerp(Shift, Mathf.Clamp(target, -MaxShift, MaxShift), 1f - Mathf.Exp(-Sharpness * dt));
        Gap = lowestGap == float.MaxValue ? 0f : lowestGap + Shift;

        if (Mathf.Abs(Shift) > 0.0005f)
        {
            var local = toWorld.Basis.Inverse() * (Vector3.Up * Shift);
            skeleton.SetBonePosePosition(_root, skeleton.GetBonePosePosition(_root) + local);
        }

        // 3) Leg IK: planted feet go exactly onto the ground under them.
        for (var f = 0; f < 2; f++)
        {
            var wanted = 0f;
            if (LegIK && hasGround[f])
                wanted = FootPlanted[f] * Mathf.Clamp(ground[f] - (sole[f] + Shift), -PlantedHeight, MaxShift);
            // Pull down onto the ground quickly; release gently as the foot lifts off.
            var rate = Mathf.Abs(wanted) > Mathf.Abs(_lift[f]) ? PlantSharpness : Sharpness * 1.5f;
            _lift[f] = Mathf.Lerp(_lift[f], wanted, 1f - Mathf.Exp(-rate * dt));
            if (Mathf.Abs(_lift[f]) > 0.002f)
                SolveLeg(skeleton, f, _lift[f]);
            FootGap[f] = hasGround[f] ? sole[f] + Shift + _lift[f] - ground[f] : float.PositiveInfinity;
            ToeWorld[f] = skeleton.GlobalTransform * skeleton.GetBoneGlobalPose(_toes[f]).Origin;
        }
    }

    /// <summary>Two-bone IK: move the ankle up by <paramref name="lift"/> metres, keeping the foot's orientation.</summary>
    private void SolveLeg(Skeleton3D skeleton, int f, float lift)
    {
        var toSkel = skeleton.GlobalTransform.AffineInverse();
        var hipPose = skeleton.GetBoneGlobalPose(_upper[f]);
        var kneePose = skeleton.GetBoneGlobalPose(_lower[f]);
        var anklePose = skeleton.GetBoneGlobalPose(_heels[f]);
        var hip = hipPose.Origin;
        var knee = kneePose.Origin;
        var ankle = anklePose.Origin;
        var target = ankle + toSkel.Basis * (Vector3.Up * lift);

        var a = hip.DistanceTo(knee);
        var b = knee.DistanceTo(ankle);
        var c = Mathf.Clamp(hip.DistanceTo(target), Mathf.Abs(a - b) + 1e-3f, a + b - 1e-3f);

        // Bend the knee so hip->ankle has length c (law of cosines), within the leg's own bend plane.
        var axis = (knee - hip).Cross(ankle - knee);
        if (axis.LengthSquared() < 1e-8f)
            axis = skeleton.GetBoneGlobalPose(_root).Basis.X; // straight leg: use the hips' side axis
        axis = axis.Normalized();
        var currentKnee = (hip - knee).AngleTo(ankle - knee);
        var wantedKnee = Mathf.Acos(Mathf.Clamp((a * a + b * b - c * c) / (2 * a * b), -1f, 1f));
        // Opening the knee angle (straightening) rotates the shin about -axis.
        RotateBoneGlobal(skeleton, _lower[f], new Quaternion(axis, currentKnee - wantedKnee));

        // Swing the whole leg from the hip so the ankle points at the target.
        var newAnkle = skeleton.GetBoneGlobalPose(_heels[f]).Origin;
        var from = (newAnkle - hip).Normalized();
        var to = (target - hip).Normalized();
        var swingAxis = from.Cross(to);
        if (swingAxis.LengthSquared() > 1e-10f)
            RotateBoneGlobal(skeleton, _upper[f], new Quaternion(swingAxis.Normalized(), from.AngleTo(to)));

        // Keep the foot's animated orientation (only its position follows the leg).
        var parent = skeleton.GetBoneParent(_heels[f]);
        var parentRot = skeleton.GetBoneGlobalPose(parent).Basis.GetRotationQuaternion();
        skeleton.SetBonePoseRotation(_heels[f], (parentRot.Inverse() * anklePose.Basis.GetRotationQuaternion()).Normalized());
    }

    private static void RotateBoneGlobal(Skeleton3D skeleton, int bone, Quaternion rotation)
    {
        var global = skeleton.GetBoneGlobalPose(bone).Basis.GetRotationQuaternion();
        var parent = skeleton.GetBoneParent(bone);
        var parentRot = parent >= 0 ? skeleton.GetBoneGlobalPose(parent).Basis.GetRotationQuaternion() : Quaternion.Identity;
        skeleton.SetBonePoseRotation(bone, (parentRot.Inverse() * (rotation * global)).Normalized());
    }

    private bool GroundUnder(Skeleton3D skeleton, Vector3 at, float soleY, out float groundY)
    {
        _ray.From = new Vector3(at.X, Mathf.Max(at.Y, soleY) + MaxShift, at.Z);
        _ray.To = new Vector3(at.X, soleY - MaxReach, at.Z);
        _ray.CollisionMask = GroundMask;
        var hit = skeleton.GetWorld3D().DirectSpaceState.IntersectRay(_ray);
        groundY = hit.Count > 0 ? ((Vector3)hit["position"]).Y : 0f;
        return hit.Count > 0;
    }

    private void Push(float gap)
    {
        _history[_historyHead] = gap;
        _historyTime[_historyHead] = _time;
        _historyHead = (_historyHead + 1) % _history.Length;
        _historyCount = Mathf.Min(_historyCount + 1, _history.Length);
    }

    private float WindowMin()
    {
        var min = float.MaxValue;
        for (var i = 0; i < _historyCount; i++)
        {
            var idx = (_historyHead - 1 - i + _history.Length) % _history.Length;
            if (_time - _historyTime[idx] > Window)
                break;
            min = Mathf.Min(min, _history[idx]);
        }
        return min == float.MaxValue ? 0f : min;
    }

    private bool Init(Skeleton3D skeleton)
    {
        if (_root >= 0)
            return true;
        _root = skeleton.FindBone(RootBone);
        _upper = new int[2]; _lower = new int[2]; _heels = new int[2]; _toes = new int[2];
        _heelSole = new float[2]; _toeSole = new float[2];
        var scaleY = skeleton.GlobalTransform.Basis.Scale.Y;
        var model = skeleton.GetParent()?.GetParent() as Node3D;
        var restOffset = model == null ? 0f : skeleton.GlobalTransform.Origin.Y - model.GlobalTransform.Origin.Y;
        for (var i = 0; i < 2; i++)
        {
            _upper[i] = skeleton.FindBone(UpperLegBones[i]);
            _lower[i] = skeleton.FindBone(LowerLegBones[i]);
            _heels[i] = skeleton.FindBone(HeelBones[i]);
            _toes[i] = skeleton.FindBone(ToeBones[i]);
            if (_root < 0 || _upper[i] < 0 || _lower[i] < 0 || _heels[i] < 0 || _toes[i] < 0)
            {
                _root = -1;
                return false;
            }
            // At rest the model's lowest point is on its feet plane (the asset pipeline guarantees it).
            _heelSole[i] = skeleton.GetBoneGlobalRest(_heels[i]).Origin.Y * scaleY + restOffset;
            _toeSole[i] = skeleton.GetBoneGlobalRest(_toes[i]).Origin.Y * scaleY + restOffset;
        }
        return true;
    }
}
