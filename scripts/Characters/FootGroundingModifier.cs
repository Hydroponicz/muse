using Godot;

namespace Muse.Characters;

/// <summary>
/// Keeps the feet on the ground: after the animation is applied, estimates where
/// each sole is, finds the ground under each foot, and shifts the whole body
/// (via the hips) so the lowest foot touches the ground. Uses the lowest point
/// over a short recent window, so running's in-air moments don't pull the body
/// down. Must be a child of the Skeleton3D and come before other modifiers.
/// </summary>
public partial class FootGroundingModifier : SkeletonModifier3D
{
    public string RootBone { get; set; } = "Hips";
    public string[] HeelBones { get; set; } = { "LeftFoot", "RightFoot" };
    public string[] ToeBones { get; set; } = { "LeftToeBase", "RightToeBase" };
    /// <summary>How far down from the feet to look for ground (m). Beyond this = airborne, no correction.</summary>
    public float MaxReach { get; set; } = 0.5f;
    /// <summary>Largest correction allowed either way (m).</summary>
    public float MaxShift { get; set; } = 0.12f;
    /// <summary>Recent-history window (s) for the lowest-foot estimate; about one run cycle.</summary>
    public float Window { get; set; } = 0.5f;
    public float Sharpness { get; set; } = 12f;
    public uint GroundMask { get; set; } = 1;

    /// <summary>Current vertical correction applied to the body (m, + = raised).</summary>
    public float Shift { get; private set; }
    /// <summary>Gap between the lowest sole and the ground this frame after correction (m), for tests.</summary>
    public float Gap { get; private set; }

    private int _root = -1;
    private int[] _heels = null!, _toes = null!;
    private float[] _heelSole = null!, _toeSole = null!; // bone height above the sole at rest (m)
    private readonly PhysicsRayQueryParameters3D _ray = new();
    private readonly float[] _history = new float[64];
    private readonly float[] _historyTime = new float[64];
    private int _historyCount, _historyHead;
    private float _time;

    public override void _ProcessModificationWithDelta(double delta)
    {
        var skeleton = GetSkeleton();
        if (skeleton == null || !Init(skeleton))
            return;
        var dt = (float)delta;
        _time += dt;
        var toWorld = skeleton.GlobalTransform;

        // Lowest sole relative to the ground under it, across both feet (heel and toe).
        var lowest = float.MaxValue;
        for (var f = 0; f < _heels.Length; f++)
        {
            lowest = Mathf.Min(lowest, SoleGap(skeleton, toWorld, _heels[f], _heelSole[f]));
            lowest = Mathf.Min(lowest, SoleGap(skeleton, toWorld, _toes[f], _toeSole[f]));
        }

        float target;
        if (lowest == float.MaxValue || lowest > MaxReach)
        {
            target = 0f; // airborne or no ground found: no correction
            _historyCount = 0;
        }
        else
        {
            Push(lowest);
            target = Mathf.Clamp(-WindowMin(), -MaxShift, MaxShift);
        }
        Shift = Mathf.Lerp(Shift, target, 1f - Mathf.Exp(-Sharpness * dt));
        Gap = lowest == float.MaxValue ? 0f : lowest + Shift;

        if (Mathf.Abs(Shift) > 0.0005f)
        {
            // World "up" by Shift metres, expressed in the root bone's parent (skeleton) space.
            var local = toWorld.Basis.Inverse() * (Vector3.Up * Shift);
            skeleton.SetBonePosePosition(_root, skeleton.GetBonePosePosition(_root) + local);
        }
    }

    private float SoleGap(Skeleton3D skeleton, Transform3D toWorld, int bone, float soleOffset)
    {
        var p = toWorld * skeleton.GetBoneGlobalPose(bone).Origin;
        var sole = p.Y - soleOffset;
        _ray.From = new Vector3(p.X, p.Y + 0.3f, p.Z);
        _ray.To = new Vector3(p.X, sole - MaxReach, p.Z);
        _ray.CollisionMask = GroundMask;
        var hit = skeleton.GetWorld3D().DirectSpaceState.IntersectRay(_ray);
        return hit.Count > 0 ? sole - ((Vector3)hit["position"]).Y : float.MaxValue;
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
        _heels = new int[HeelBones.Length];
        _toes = new int[ToeBones.Length];
        _heelSole = new float[HeelBones.Length];
        _toeSole = new float[ToeBones.Length];
        var scaleY = skeleton.GlobalTransform.Basis.Scale.Y;
        // At rest the model stands with its lowest point on y = 0 (the asset pipeline guarantees it).
        for (var i = 0; i < HeelBones.Length; i++)
        {
            _heels[i] = skeleton.FindBone(HeelBones[i]);
            _toes[i] = skeleton.FindBone(ToeBones[i]);
            if (_heels[i] < 0 || _toes[i] < 0 || _root < 0)
            {
                _root = -1;
                return false;
            }
            _heelSole[i] = skeleton.GetBoneGlobalRest(_heels[i]).Origin.Y * scaleY + RestOffset(skeleton);
            _toeSole[i] = skeleton.GetBoneGlobalRest(_toes[i]).Origin.Y * scaleY + RestOffset(skeleton);
        }
        return true;
    }

    /// <summary>Height of the skeleton origin above the model's feet plane (usually 0).</summary>
    private static float RestOffset(Skeleton3D skeleton)
    {
        var model = skeleton.GetParent()?.GetParent() as Node3D; // Armature -> model root
        return model == null ? 0f : (skeleton.GlobalTransform.Origin.Y - model.GlobalTransform.Origin.Y);
    }
}
