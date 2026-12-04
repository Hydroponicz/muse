using System;
using System.Collections.Generic;
using Godot;

namespace Muse.Characters;

/// <summary>
/// Ragdoll for the soldier rig. The imported skeleton is scaled (~0.01, centimetre bones), which
/// Godot's PhysicalBone3D can't handle, so the ragdoll is built from plain world-space rigid
/// bodies joined by joints, and this modifier poses the bones from them.
/// Lifecycle: <see cref="Begin"/> captures the pose the character died in (inside the modifier,
/// where the animated pose is readable), builds the bodies next frame, simulates, and after
/// <see cref="SettleSeconds"/> (or when everything sleeps) freezes the pose into the skeleton
/// and deletes the bodies: a settled corpse costs no physics at all.
/// </summary>
public partial class RagdollModifier : SkeletonModifier3D
{
    public enum Phase { Off, Capturing, Simulating, Frozen }

    /// <summary>Physics layer of the ragdoll bodies (layer 5). They collide with the world only.</summary>
    public const uint RagdollLayer = 16;

    public CharacterModel Model { get; set; } = null!;
    public Phase State { get; private set; } = Phase.Off;
    public float SettleSeconds { get; set; } = 4f;
    /// <summary>Push from a bullet (N·s) on the body part it hit.</summary>
    public float BulletImpulse { get; set; } = 22f;
    /// <summary>Speed (m/s) an explosion throws the body at, at full strength.</summary>
    public float BlastSpeed { get; set; } = 5f;
    /// <summary>Raised once the body has settled and been frozen.</summary>
    public event Action? Frozen;

    /// <summary>Seconds simulated so far (tests / debug).</summary>
    public float SimTime { get; private set; }
    /// <summary>World position of the hips body (tests / debug).</summary>
    public Vector3? HipsPosition => _parts.Count > 0 && IsInstanceValid(_parts[0].Body) ? _parts[0].Body.GlobalPosition : null;
    public int BodyCount => _parts.Count;

    private sealed class Part
    {
        public int Bone, End, Parent; // Parent = index into _parts, -1 = none
        public float Radius, Mass;
        public JointKind Joint;
        public float Swing, Twist; // degrees (cone twist) / hinge range
        public RigidBody3D Body = null!;
        public Transform3D BodyToBone; // body frame -> bone global frame (includes the bone scale)
    }

    private enum JointKind { None, Cone, Hinge }

    // Part table: bone, end bone (sets length), parent part, radius, mass, joint.
    private static readonly (string Bone, string End, int Parent, float Radius, float Mass, JointKind Joint, float Swing, float Twist)[] Layout =
    {
        ("Hips", "Spine01", -1, 0.14f, 12f, JointKind.None, 0, 0),        // 0
        ("Spine01", "Spine", 0, 0.14f, 10f, JointKind.Cone, 25, 15),     // 1
        ("Spine", "neck", 1, 0.17f, 15f, JointKind.Cone, 25, 15),        // 2
        ("Head", "head_end", 2, 0.10f, 5f, JointKind.Cone, 40, 40),      // 3
        ("LeftArm", "LeftForeArm", 2, 0.06f, 2.5f, JointKind.Cone, 80, 40), // 4
        ("LeftForeArm", "LeftHand", 4, 0.05f, 1.5f, JointKind.Hinge, 0, 130),
        ("RightArm", "RightForeArm", 2, 0.06f, 2.5f, JointKind.Cone, 80, 40),
        ("RightForeArm", "RightHand", 6, 0.05f, 1.5f, JointKind.Hinge, 0, 130),
        ("LeftUpLeg", "LeftLeg", 0, 0.08f, 8f, JointKind.Cone, 55, 20),
        ("LeftLeg", "LeftFoot", 8, 0.065f, 4f, JointKind.Hinge, 0, -130),
        ("RightUpLeg", "RightLeg", 0, 0.08f, 8f, JointKind.Cone, 55, 20),
        ("RightLeg", "RightFoot", 10, 0.065f, 4f, JointKind.Hinge, 0, -130),
    };

    private readonly List<Part> _parts = new();
    private Node? _container;
    private int[] _partOfBone = Array.Empty<int>();
    private Transform3D[] _captured = Array.Empty<Transform3D>(); // bone globals (skeleton space)
    private Transform3D[] _local = Array.Empty<Transform3D>();    // bone local to parent, at capture
    private Transform3D[] _pose = Array.Empty<Transform3D>();     // latest posed globals
    private Vector3 _velocity;
    private (Vector3 Point, Vector3 Direction, bool Blast, float Strength)? _push;
    private float _quietTime;
    private bool _buildQueued;

    /// <summary>Go limp now. <paramref name="velocity"/>: the character's velocity; <paramref name="hitPoint"/>
    /// / <paramref name="hitDirection"/>: the killing hit (direction zero = none); <paramref name="blast"/>: an explosion.</summary>
    public void Begin(Vector3 velocity, Vector3 hitPoint, Vector3 hitDirection, bool blast = false, float strength = 1f)
    {
        if (State is Phase.Capturing or Phase.Simulating)
            return;
        _velocity = velocity;
        _push = hitDirection.LengthSquared() > 1e-6f ? (hitPoint, hitDirection.Normalized(), blast, strength) : null;
        State = Phase.Capturing;
        _buildQueued = false;
        SimTime = 0f;
        _quietTime = 0f;
        Active = true;
    }

    /// <summary>Back to animation (dummy reset / revive): deletes the bodies, restores the rest pose.</summary>
    public void Stop()
    {
        FreeBodies();
        State = Phase.Off;
        Active = false;
        var s = GetSkeleton();
        s?.ResetBonePoses();
        if (Model?.Tree != null)
            Model.Tree.Active = true;
    }

    /// <summary>Push a ragdoll that is still simulating (e.g. shot or caught in a blast after death).</summary>
    public void Push(Vector3 point, Vector3 direction, bool blast, float strength)
    {
        if (State == Phase.Simulating)
            ApplyPush(point, direction.Normalized(), blast, strength);
        else if (State == Phase.Capturing)
            _push = (point, direction.Normalized(), blast, strength);
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        var skeleton = GetSkeleton();
        if (skeleton == null)
            return;
        if (State == Phase.Capturing)
        {
            if (!_buildQueued)
            {
                _buildQueued = true;
                Capture(skeleton);
                Callable.From(Build).CallDeferred();
            }
            return; // the animated pose stays this frame
        }
        if (State != Phase.Simulating || _parts.Count == 0)
            return;

        var toSkeleton = skeleton.GlobalTransform.AffineInverse();
        var count = skeleton.GetBoneCount();
        for (var b = 0; b < count; b++)
        {
            var part = _partOfBone[b];
            if (part >= 0)
                _pose[b] = toSkeleton * _parts[part].Body.GlobalTransform * _parts[part].BodyToBone;
            else
            {
                var parent = skeleton.GetBoneParent(b);
                _pose[b] = parent >= 0 ? _pose[parent] * _local[b] : _captured[b];
            }
            skeleton.SetBoneGlobalPose(b, _pose[b]);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (State != Phase.Simulating || _parts.Count == 0)
            return;
        SimTime += (float)delta;
        var quiet = true;
        foreach (var p in _parts)
            if (!p.Body.Sleeping && p.Body.LinearVelocity.LengthSquared() > 0.04f * 0.04f)
                quiet = false;
        _quietTime = quiet ? _quietTime + (float)delta : 0f;
        if (SimTime >= SettleSeconds || (SimTime > 1f && _quietTime > 0.5f))
            Freeze();
    }

    private void Capture(Skeleton3D skeleton)
    {
        var count = skeleton.GetBoneCount();
        _captured = new Transform3D[count];
        _local = new Transform3D[count];
        _pose = new Transform3D[count];
        for (var b = 0; b < count; b++)
            _captured[b] = skeleton.GetBoneGlobalPose(b);
        for (var b = 0; b < count; b++)
        {
            var parent = skeleton.GetBoneParent(b);
            _local[b] = parent >= 0 ? _captured[parent].AffineInverse() * _captured[b] : _captured[b];
        }
    }

    private void Build()
    {
        var skeleton = GetSkeleton();
        _buildQueued = false;
        if (skeleton == null || State != Phase.Capturing || _captured.Length != skeleton.GetBoneCount())
            return;
        if (Model.Tree != null)
            Model.Tree.Active = false;
        FreeBodies();
        _partOfBone = new int[skeleton.GetBoneCount()];
        Array.Fill(_partOfBone, -1);

        // A plain Node container: its Node3D children have no 3D parent, so they live in world space
        // (unaffected by the skeleton's scale).
        _container = new Node { Name = "RagdollBodies" };
        Model.AddChild(_container);
        var ownBody = FindOwnBody();
        var toWorld = skeleton.GlobalTransform;

        foreach (var l in Layout)
        {
            var bone = skeleton.FindBone(l.Bone);
            var end = skeleton.FindBone(l.End);
            if (bone < 0 || end < 0)
            {
                _parts.Add(null!);
                continue;
            }
            var boneXf = toWorld * _captured[bone];
            var a = boneXf.Origin;
            var b = (toWorld * _captured[end]).Origin;
            var axis = b - a;
            var length = Mathf.Max(axis.Length(), 0.05f);
            var dir = axis / length;
            // Body frame: Y along the bone, X roughly the bone's own X (keeps twist sensible).
            var x = boneXf.Basis.X.Normalized();
            x = (x - dir * x.Dot(dir)).Normalized();
            if (x.LengthSquared() < 0.5f) x = dir.Cross(Vector3.Forward).Normalized();
            var basis = new Basis(x, dir, x.Cross(dir)).Orthonormalized();
            var body = new RigidBody3D
            {
                Name = l.Bone,
                Mass = l.Mass,
                CollisionLayer = RagdollLayer,
                CollisionMask = 1,
                LinearDamp = 0.1f,
                AngularDamp = 2f,
                ContinuousCd = l.Radius < 0.07f,
                CanSleep = true,
                GlobalTransform = new Transform3D(basis, (a + b) * 0.5f),
            };
            var shape = new CapsuleShape3D { Radius = l.Radius, Height = Mathf.Max(length + l.Radius * 0.6f, l.Radius * 2.05f) };
            body.AddChild(new CollisionShape3D { Shape = shape });
            body.PhysicsMaterialOverride = new PhysicsMaterial { Friction = 0.9f, Bounce = 0.05f };
            _container.AddChild(body);
            body.GlobalTransform = new Transform3D(basis, (a + b) * 0.5f);
            body.LinearVelocity = _velocity;
            if (ownBody != null) body.AddCollisionExceptionWith(ownBody);
            var part = new Part
            {
                Bone = bone, End = end, Parent = l.Parent, Radius = l.Radius, Mass = l.Mass,
                Joint = l.Joint, Swing = l.Swing, Twist = l.Twist, Body = body,
                BodyToBone = body.GlobalTransform.AffineInverse() * boneXf,
            };
            _partOfBone[bone] = _parts.Count;
            _parts.Add(part);
        }
        if (_parts.Exists(p => p == null))
        {
            // Not the expected rig: no ragdoll, keep the frozen captured pose via the animation.
            FreeBodies();
            State = Phase.Off;
            Active = false;
            if (Model.Tree != null) Model.Tree.Active = true;
            return;
        }

        var right = (Model.GlobalBasis.X).Normalized();
        foreach (var p in _parts)
        {
            if (p.Parent < 0)
                continue;
            var parent = _parts[p.Parent];
            var pivot = (toWorld * _captured[p.Bone]).Origin;
            var along = p.Body.GlobalBasis.Y.Normalized();
            Joint3D joint;
            if (p.Joint == JointKind.Hinge)
            {
                // Hinge axis (joint Z) = the character's right; limits set the bend direction.
                var z = (right - along * right.Dot(along)).Normalized();
                var hinge = new HingeJoint3D { GlobalTransform = new Transform3D(new Basis(along.Cross(z), along, z).Orthonormalized(), pivot) };
                hinge.SetFlag(HingeJoint3D.Flag.UseLimit, true);
                var lo = Mathf.Min(0f, p.Twist);
                var hi = Mathf.Max(0f, p.Twist);
                hinge.SetParam(HingeJoint3D.Param.LimitLower, Mathf.DegToRad(lo - 3f));
                hinge.SetParam(HingeJoint3D.Param.LimitUpper, Mathf.DegToRad(hi + 3f));
                joint = hinge;
            }
            else
            {
                // Cone twist: the twist axis (joint X) runs along the child bone.
                var helper = Mathf.Abs(along.Dot(Vector3.Up)) > 0.9f ? Vector3.Forward : Vector3.Up;
                var y = helper.Cross(along).Normalized();
                var cone = new ConeTwistJoint3D { GlobalTransform = new Transform3D(new Basis(along, y, along.Cross(y)).Orthonormalized(), pivot) };
                cone.SetParam(ConeTwistJoint3D.Param.SwingSpan, Mathf.DegToRad(p.Swing));
                cone.SetParam(ConeTwistJoint3D.Param.TwistSpan, Mathf.DegToRad(p.Twist));
                cone.SetParam(ConeTwistJoint3D.Param.Softness, 0.8f);
                cone.SetParam(ConeTwistJoint3D.Param.Relaxation, 1f);
                joint = cone;
            }
            joint.ExcludeNodesFromCollision = true;
            _container.AddChild(joint);
            joint.NodeA = joint.GetPathTo(parent.Body);
            joint.NodeB = joint.GetPathTo(p.Body);
        }
        if (_push is { } push)
            ApplyPush(push.Point, push.Direction, push.Blast, push.Strength);
        _push = null;
        State = Phase.Simulating;
    }

    private void ApplyPush(Vector3 point, Vector3 direction, bool blast, float strength)
    {
        if (_parts.Count == 0)
            return;
        if (blast)
        {
            // Throw every part away from the blast and a little up.
            foreach (var p in _parts)
            {
                var away = p.Body.GlobalPosition - point;
                away.Y = Mathf.Max(away.Y, 0f);
                var d = (away.Normalized() + Vector3.Up * 0.5f).Normalized();
                p.Body.LinearVelocity += d * BlastSpeed * strength;
            }
            return;
        }
        Part? nearest = null;
        var best = float.MaxValue;
        foreach (var p in _parts)
        {
            var dist = p.Body.GlobalPosition.DistanceSquaredTo(point);
            if (dist < best) { best = dist; nearest = p; }
        }
        nearest!.Body.ApplyImpulse(direction * BulletImpulse * strength, point - nearest.Body.GlobalPosition);
        // A little to the whole body so it doesn't just fold at one joint.
        foreach (var p in _parts)
            p.Body.LinearVelocity += direction * 0.6f * strength;
    }

    private void Freeze()
    {
        var skeleton = GetSkeleton();
        if (skeleton == null)
            return;
        // Write the final pose as the skeleton's own pose (animation stays off), then go idle.
        var count = skeleton.GetBoneCount();
        for (var b = 0; b < count; b++)
        {
            var parent = skeleton.GetBoneParent(b);
            var local = parent >= 0 ? _pose[parent].AffineInverse() * _pose[b] : _pose[b];
            skeleton.SetBonePosePosition(b, local.Origin);
            skeleton.SetBonePoseRotation(b, local.Basis.GetRotationQuaternion());
            skeleton.SetBonePoseScale(b, local.Basis.Scale);
        }
        FreeBodies();
        State = Phase.Frozen;
        Active = false;
        Frozen?.Invoke();
    }

    private void FreeBodies()
    {
        _container?.QueueFree();
        _container = null;
        _parts.Clear();
    }

    private CollisionObject3D? FindOwnBody()
    {
        for (Node? n = Model; n != null; n = n.GetParent())
            if (n is CollisionObject3D c)
                return c;
        return null;
    }

    public override void _ExitTree() => FreeBodies();
}
