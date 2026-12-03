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

    private readonly List<HitBox> _boxes = new();
    private Node3D? _heart;
    private const float HeartRadius = 0.07f;

    public override void _Ready() => Callable.From(Build).CallDeferred();

    public IReadOnlyList<HitBox> Boxes => _boxes;
    public Vector3 HeartPosition => _heart?.GlobalPosition ?? GlobalPosition;
    public bool Built => _heart != null;

    public void SetVisible(bool visible)
    {
        ShowBoxes = visible;
        foreach (var b in _boxes)
            foreach (var c in b.GetChildren())
                if (c is MeshInstance3D m) m.Visible = visible;
        if (_heart?.GetChildOrNull<MeshInstance3D>(0) is { } hm) hm.Visible = visible;
    }

    /// <summary>The zone a shot hits: the heart if the ray passes through it, else the box's zone.</summary>
    public HitZone ResolveZone(HitBox box, Vector3 from, Vector3 direction)
    {
        if (box.Zone is HitZone.Chest && _heart != null)
        {
            var c = _heart.GlobalPosition;
            var t = (c - from).Dot(direction);
            if (t > 0 && (from + direction * t).DistanceTo(c) <= HeartRadius)
                return HitZone.Heart;
        }
        return box.Zone;
    }

    private void Build()
    {
        Pose(out var at);
        // Zone, bone the box rides on, from-point, to-point, radius (metres).
        Capsule(HitZone.Head, "Head", at("Head"), at("head_end"), 0.11f);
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
        // Heart: inside the chest, a little to the character's left and toward the front.
        // (The glTF model root is turned 180 deg inside CharacterModel, so its +Z is the character's forward.)
        var chestMid = (at("Spine01") + at("Spine")) * 0.5f;
        var forward = Skeleton.GetParent<Node3D>().GetParent<Node3D>().GlobalBasis.Z.Normalized();
        var left = Vector3.Up.Cross(forward).Normalized();
        _heart = new Node3D { Name = "Heart" };
        Attach("Spine").AddChild(_heart);
        _heart.Transform = Local("Spine", new Transform3D(Basis.Identity, chestMid + left * 0.04f + forward * 0.06f));
        var hm = new MeshInstance3D { Mesh = new SphereMesh { Radius = HeartRadius, Height = HeartRadius * 2 }, Visible = ShowBoxes, MaterialOverride = Debug(new Color(1, 0, 0.3f, 0.7f)) };
        _heart.AddChild(hm);
        SetVisible(ShowBoxes);
    }

    /// <summary>Bone positions in the REST pose (world space). Hitboxes are laid out on the rest
    /// pose and attached to their bones, so they follow any animation exactly.</summary>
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
