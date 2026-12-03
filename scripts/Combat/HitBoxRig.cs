using System.Linq;
using System.Collections.Generic;
using Godot;
using Muse.Core.Combat;

namespace Muse.Combat;

/// <summary>A body-part hitbox (Area3D on the hitbox physics layer) that knows its zone and owner.</summary>
public partial class HitBox : Area3D
{
    public HitZone Zone { get; set; }
    public HealthComponent Health { get; set; } = null!;
    public HitBoxRig Rig { get; set; } = null!;
}

/// <summary>
/// Builds hitboxes on a character's skeleton bones so they follow the animation:
/// head, heart, chest, abdomen, upper/lower arms and legs. Shots query the hitbox layer;
/// <see cref="ResolveZone"/> also checks the small heart sphere inside the chest.
/// </summary>
public partial class HitBoxRig : Node3D
{
    public const uint HitBoxLayer = 4; // physics layer 3

    public Skeleton3D Skeleton { get; set; } = null!;
    public HealthComponent Health { get; set; } = null!;
    public bool ShowBoxes { get; set; }
    public bool ShowOrgans { get; set; }

    private readonly List<HitBox> _boxes = new();
    private readonly List<(Organ Organ, Node3D Node, float Radius)> _organs = new();
    private Node3D? _heart;
    /// <summary>How far past the entry point a bullet is traced through the body (m).</summary>
    public float PenetrationDepth { get; set; } = 0.45f;

    public override void _Ready() => Callable.From(Build).CallDeferred();

    public IReadOnlyList<HitBox> Boxes => _boxes;
    public Vector3 HeartPosition => _heart?.GlobalPosition ?? GlobalPosition;
    public Vector3 OrganPosition(Organ organ) => _organs.First(o => o.Organ == organ).Node.GlobalPosition;

    /// <summary>Organs/vessels a bullet passes through, entering at <paramref name="entry"/> along
    /// <paramref name="direction"/> (traced <see cref="PenetrationDepth"/> metres into the body).</summary>
    public List<Organ> OrgansHit(Vector3 entry, Vector3 direction)
    {
        var start = entry - direction * 0.05f; // tolerate entry points just inside the surface
        var end = entry + direction * PenetrationDepth;
        var hit = new List<Organ>();
        foreach (var (organ, node, radius) in _organs)
        {
            if (hit.Contains(organ)) continue;
            var c = node.GlobalPosition;
            var t = Mathf.Clamp((c - start).Dot(end - start) / (end - start).LengthSquared(), 0f, 1f);
            if ((start + (end - start) * t).DistanceTo(c) <= radius)
                hit.Add(organ);
        }
        return hit;
    }
    public bool Built => _heart != null;

    /// <summary>Show the body-part hitboxes (coloured capsules).</summary>
    public void SetVisible(bool visible)
    {
        ShowBoxes = visible;
        foreach (var b in _boxes)
            foreach (var c in b.GetChildren())
                if (c is MeshInstance3D m) m.Visible = visible;
    }

    /// <summary>Show the organ/vessel volumes inside the body (drawn through the skin).</summary>
    public void SetOrgansVisible(bool visible)
    {
        ShowOrgans = visible;
        foreach (var (_, node, _) in _organs)
            if (node.GetChildOrNull<MeshInstance3D>(0) is { } m) m.Visible = visible;
    }



    private void Build()
    {
        Pose(out var at);
        // Zone, bone the box rides on, from-point, to-point, radius (metres).
        // Head: fitted to the placeholder soldier (pulled in from the top and bottom); re-fit for final models.
        Capsule(HitZone.Head, "Head", at("Head").Lerp(at("head_end"), 0.15f), at("Head").Lerp(at("head_end"), 0.8f), 0.09f);
        Capsule(HitZone.Chest, "Spine", at("Spine01"), at("neck"), 0.17f);
        Capsule(HitZone.Abdomen, "Spine02", at("Hips"), at("Spine01"), 0.16f);
        foreach (var side in new[] { "Left", "Right" })
        {
            var arm = side == "Left" ? HitZone.LeftArm : HitZone.RightArm;
            var leg = side == "Left" ? HitZone.LeftLeg : HitZone.RightLeg;
            Capsule(arm, $"{side}Arm", at($"{side}Arm"), at($"{side}ForeArm"), 0.06f);
            Capsule(arm, $"{side}ForeArm", at($"{side}ForeArm"), at($"{side}Hand"), 0.05f);
            Capsule(leg, $"{side}UpLeg", at($"{side}UpLeg"), at($"{side}Leg"), 0.08f);
            Capsule(leg, $"{side}Leg", at($"{side}Leg"), at($"{side}Foot"), 0.065f);
        }
        // Organs and vessels, laid out from the rest pose (character's forward/left/up).
        // (The glTF model root is turned 180 deg inside CharacterModel, so its +Z is forward.)
        var fwd = Skeleton.GetParent<Node3D>().GetParent<Node3D>().GlobalBasis.Z.Normalized();
        var left = Vector3.Up.Cross(fwd).Normalized();
        var chest = (at("Spine01") + at("Spine")) * 0.5f;
        var neckMid = (at("neck") + at("Head")) * 0.5f;
        Organ_(Organ.Brain, "Head", (at("Head") + at("head_end")) * 0.5f + fwd * 0.01f, 0.075f);
        _heart = Organ_(Organ.Heart, "Spine", chest + left * 0.035f + fwd * 0.05f, 0.055f);
        Organ_(Organ.LungLeft, "Spine", chest + left * 0.09f + Vector3.Up * 0.03f, 0.075f);
        Organ_(Organ.LungRight, "Spine", chest - left * 0.09f + Vector3.Up * 0.03f, 0.075f);
        Organ_(Organ.Liver, "Spine01", at("Spine01").Lerp(at("Spine02"), 0.3f) - left * 0.07f + fwd * 0.03f, 0.07f);
        Organ_(Organ.Kidney, "Spine02", at("Spine02") + left * 0.06f - fwd * 0.05f, 0.04f);
        Organ_(Organ.Kidney, "Spine02", at("Spine02") - left * 0.06f - fwd * 0.05f, 0.04f);
        Chain(Organ.UpperSpine, "Spine", at("Head") - fwd * 0.03f, at("Spine01") - fwd * 0.08f, 0.03f, 5);
        Chain(Organ.LowerSpine, "Spine02", at("Spine01") - fwd * 0.08f, at("Hips") - fwd * 0.07f, 0.03f, 4);
        foreach (var side in new[] { 1f, -1f })
        {
            Chain(Organ.NeckArtery, "neck", at("neck") + left * side * 0.035f + fwd * 0.02f, neckMid + left * side * 0.035f + fwd * 0.02f, 0.018f, 3);
            var up = side > 0 ? "LeftUpLeg" : "RightUpLeg";
            var kneeBone = side > 0 ? "LeftLeg" : "RightLeg";
            var inward = -left * side * 0.03f;
            Chain(side > 0 ? Organ.FemoralLeft : Organ.FemoralRight, up, at(up) + inward + fwd * 0.02f, at(up).Lerp(at(kneeBone), 0.45f) + inward + fwd * 0.02f, 0.022f, 4);
        }
        SetVisible(ShowBoxes);
    }

    /// <summary>Bone positions in the REST pose (world space). Hitboxes are laid out on the rest
    /// pose and attached to their bones, so they follow any animation exactly.</summary>
    private Node3D Organ_(Organ organ, string bone, Vector3 world, float radius)
    {
        var n = new Node3D { Name = $"{organ}" };
        Attach(bone).AddChild(n);
        n.Transform = Local(bone, new Transform3D(Basis.Identity, world));
        n.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = radius, Height = radius * 2 }, Visible = ShowOrgans, MaterialOverride = Debug(OrganColor(organ)) });
        _organs.Add((organ, n, radius));
        return n;
    }

    private void Chain(Organ organ, string bone, Vector3 a, Vector3 b, float radius, int count)
    {
        for (var i = 0; i < count; i++)
            Organ_(organ, bone, a.Lerp(b, count == 1 ? 0.5f : i / (float)(count - 1)), radius);
    }

    private void Pose(out System.Func<string, Vector3> at)
    {
        at = bone => RestXf(bone).Origin;
    }

    private Transform3D RestXf(string bone) => Skeleton.GlobalTransform * Skeleton.GetBoneGlobalRest(Skeleton.FindBone(bone));

    /// <summary>A world-space (rest pose) transform expressed relative to a bone's attachment.
    /// The inverse also cancels the skeleton's glTF scale, so shapes stay in metres.</summary>
    private Transform3D Local(string bone, Transform3D world) => RestXf(bone).AffineInverse() * world;

    private readonly Dictionary<string, BoneAttachment3D> _attachments = new();

    private BoneAttachment3D Attach(string bone)
    {
        if (_attachments.TryGetValue(bone, out var a))
            return a;
        a = new BoneAttachment3D { Name = $"Hit_{bone}", BoneName = bone };
        Skeleton.AddChild(a);
        _attachments[bone] = a;
        return a;
    }

    private void Capsule(HitZone zone, string bone, Vector3 from, Vector3 to, float radius)
    {
        var box = new HitBox { Zone = zone, Health = Health, Rig = this, Name = $"{zone}_{bone}", CollisionLayer = HitBoxLayer, CollisionMask = 0, Monitoring = false, Monitorable = true };
        Attach(bone).AddChild(box);
        var length = Mathf.Max(from.DistanceTo(to), 0.01f);
        var basis = Basis.LookingAt((to - from).Normalized(), Mathf.Abs((to - from).Normalized().Dot(Vector3.Up)) > 0.9f ? Vector3.Forward : Vector3.Up)
            * new Basis(Vector3.Right, Mathf.Pi / 2); // capsule's axis is Y; LookingAt aims -Z
        box.Transform = Local(bone, new Transform3D(basis, (from + to) * 0.5f));
        var shape = new CapsuleShape3D { Radius = radius, Height = length + radius * 2 };
        box.AddChild(new CollisionShape3D { Shape = shape });
        box.AddChild(new MeshInstance3D { Mesh = new CapsuleMesh { Radius = radius, Height = length + radius * 2 }, Visible = ShowBoxes, MaterialOverride = Debug(ZoneColor(zone)) });
        _boxes.Add(box);
    }

    /// <summary>Instantly lethal = red, fast bleeds = orange/yellow, spine = purple.</summary>
    private static Color OrganColor(Organ o) => o switch
    {
        Organ.Brain or Organ.Heart => new Color(1f, 0.05f, 0.1f, 0.9f),
        Organ.UpperSpine or Organ.LowerSpine => new Color(0.75f, 0.3f, 1f, 0.9f),
        Organ.NeckArtery or Organ.FemoralLeft or Organ.FemoralRight => new Color(1f, 0.45f, 0f, 0.9f),
        _ => new Color(1f, 0.85f, 0.25f, 0.85f), // lungs, liver, kidneys
    };

    private static Color ZoneColor(HitZone z) => z switch
    {
        HitZone.Head => new Color(1, 0.2f, 0.2f, 0.45f),
        HitZone.Chest => new Color(1, 0.6f, 0.1f, 0.4f),
        HitZone.Abdomen => new Color(1, 0.9f, 0.2f, 0.4f),
        HitZone.LeftArm or HitZone.RightArm => new Color(0.3f, 0.6f, 1f, 0.4f),
        _ => new Color(0.3f, 1f, 0.5f, 0.4f),
    };

    private static StandardMaterial3D Debug(Color c) => new()
    {
        AlbedoColor = c,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        NoDepthTest = true,
    };
}
