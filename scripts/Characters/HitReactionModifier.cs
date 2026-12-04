using Godot;
using Muse.Core.Combat;

namespace Muse.Characters;

/// <summary>
/// Procedural hit reactions on top of the animation: the hit part is knocked along the bullet's
/// direction and springs back (torso leans back, head snaps, an arm swings, a leg buckles).
/// Each part is a damped spring, so repeated hits add up and everything settles on its own.
/// Runs before the weapon rig, so the weapon follows the jolted shoulders.
/// </summary>
public partial class HitReactionModifier : SkeletonModifier3D
{
    /// <summary>The character root (gives the up / right directions).</summary>
    public Node3D Body { get; set; } = null!;
    /// <summary>Global strength multiplier (debug).</summary>
    public float Strength { get; set; } = 1f;
    /// <summary>Spring stiffness and damping: higher stiffness = snappier recovery.</summary>
    public float Stiffness { get; set; } = 170f;
    public float Damping { get; set; } = 16f;

    /// <summary>Largest jolt per part at full strength (degrees).</summary>
    public float TorsoDegrees { get; set; } = 16f;
    public float HeadDegrees { get; set; } = 28f;
    public float ArmDegrees { get; set; } = 30f;
    public float LegDegrees { get; set; } = 22f;

    private readonly Spring[] _springs = new Spring[6];
    private int _hips = -1, _spine01, _spine, _head, _neck, _lArm, _rArm, _lUpLeg, _rUpLeg, _lLeg, _rLeg;

    /// <summary>Current largest jolt (degrees), for tests / debug.</summary>
    public float CurrentDegrees
    {
        get
        {
            var m = 0f;
            foreach (var s in _springs) m = Mathf.Max(m, Mathf.RadToDeg(s.Angle.Length()));
            return m;
        }
    }

    private struct Spring
    {
        public Vector3 Angle;    // world axis * radians
        public Vector3 Velocity; // world axis * radians / s
    }

    /// <summary>Knock a body part. <paramref name="direction"/> = which way the bullet was travelling.</summary>
    public void React(HitReaction reaction, Vector3 direction)
    {
        if (Body == null || Strength <= 0f)
            return;
        var up = Vector3.Up;
        var flat = new Vector3(direction.X, 0, direction.Z);
        if (flat.LengthSquared() < 1e-4f)
            flat = Body.GlobalBasis.Z; // unknown direction: knocked backward
        flat = flat.Normalized();
        // Rotating about up x d moves the top of the part along d.
        var axis = up.Cross(flat).Normalized();
        var degrees = reaction.Part switch
        {
            ReactionPart.Head => HeadDegrees,
            ReactionPart.Torso => TorsoDegrees,
            ReactionPart.LeftArm or ReactionPart.RightArm => ArmDegrees,
            _ => LegDegrees,
        };
        if (reaction.Part is ReactionPart.LeftLeg or ReactionPart.RightLeg)
            axis = Body.GlobalBasis.X.Normalized(); // the leg buckles: thigh forward, knee bends
        // Initial speed for a peak of about `degrees` (a damped spring peaks near v / w0).
        var w0 = Mathf.Sqrt(Stiffness);
        var speed = Mathf.DegToRad(degrees) * reaction.Strength * Strength * w0 * 1.35f;
        ref var s = ref _springs[(int)reaction.Part];
        s.Velocity += axis * speed;
        // Torso hits also nudge the head a little, head hits the upper torso.
        if (reaction.Part == ReactionPart.Torso)
            _springs[(int)ReactionPart.Head].Velocity += axis * speed * 0.5f;
        if (reaction.Part == ReactionPart.Head)
            _springs[(int)ReactionPart.Torso].Velocity += axis * speed * 0.25f;
    }

    public void Clear()
    {
        for (var i = 0; i < _springs.Length; i++) _springs[i] = default;
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        var skeleton = GetSkeleton();
        if (skeleton == null || Body == null || !Init(skeleton))
            return;
        var dt = Mathf.Min((float)delta, 0.05f);
        var any = false;
        for (var i = 0; i < _springs.Length; i++)
        {
            ref var s = ref _springs[i];
            // Semi-implicit Euler on a damped spring.
            s.Velocity += (-Stiffness * s.Angle - Damping * s.Velocity) * dt;
            s.Angle += s.Velocity * dt;
            if (s.Angle.LengthSquared() < 1e-7f && s.Velocity.LengthSquared() < 1e-6f)
                s = default;
            else
                any = true;
        }
        if (!any)
            return;
        var toSkel = skeleton.GlobalTransform.Basis.Inverse();
        void Rot(int bone, Vector3 worldAngle, float share)
        {
            var len = worldAngle.Length() * share;
            if (bone < 0 || len < 1e-5f) return;
            var axis = (toSkel * worldAngle).Normalized();
            var pose = skeleton.GetBoneGlobalPose(bone);
            pose.Basis = new Basis(new Quaternion(axis, len)) * pose.Basis;
            skeleton.SetBoneGlobalPose(bone, pose);
        }
        var torso = _springs[(int)ReactionPart.Torso].Angle;
        Rot(_spine01, torso, 0.5f);
        Rot(_spine, torso, 0.5f);
        Rot(_neck, _springs[(int)ReactionPart.Head].Angle, 0.4f);
        Rot(_head, _springs[(int)ReactionPart.Head].Angle, 0.6f);
        Rot(_lArm, _springs[(int)ReactionPart.LeftArm].Angle, 1f);
        Rot(_rArm, _springs[(int)ReactionPart.RightArm].Angle, 1f);
        // Leg buckle: thigh swings forward, the shin back twice as far (the knee bends).
        var l = _springs[(int)ReactionPart.LeftLeg].Angle;
        var r = _springs[(int)ReactionPart.RightLeg].Angle;
        Rot(_lUpLeg, -l, 1f);
        Rot(_lLeg, l, 2f);
        Rot(_rUpLeg, -r, 1f);
        Rot(_rLeg, r, 2f);
    }

    private bool Init(Skeleton3D s)
    {
        if (_hips >= 0)
            return true;
        _hips = s.FindBone("Hips");
        if (_hips < 0)
            return false;
        _spine01 = s.FindBone("Spine01"); _spine = s.FindBone("Spine");
        _neck = s.FindBone("neck"); _head = s.FindBone("Head");
        _lArm = s.FindBone("LeftArm"); _rArm = s.FindBone("RightArm");
        _lUpLeg = s.FindBone("LeftUpLeg"); _rUpLeg = s.FindBone("RightUpLeg");
        _lLeg = s.FindBone("LeftLeg"); _rLeg = s.FindBone("RightLeg");
        return true;
    }
}
