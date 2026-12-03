using System;
using System.Collections.Generic;
using Godot;
using Muse.Core.Combat;

namespace Muse.Combat;

/// <summary>How the weapon in hand is carried.</summary>
public enum CarryMode
{
    /// <summary>Low ready: muzzle down in front, the default while moving.</summary>
    Ready,
    /// <summary>Pointed at the crosshair (aiming, or briefly after hip-firing).</summary>
    Aim,
    /// <summary>High ready: pulled in and up because the barrel would hit a wall.</summary>
    High,
    /// <summary>Sprinting: weapon low and across the body.</summary>
    Sprint,
}

/// <summary>A weapon model and its named points (from the weapon .glb, see assets/weapons/RECIPE.md).</summary>
public sealed class WeaponView
{
    public required WeaponDefinition Definition { get; init; }
    public required Node3D Root { get; init; }
    public required Node3D Muzzle { get; init; }
    public required Node3D GripR { get; init; }
    public required Node3D GripL { get; init; }
    public required Node3D MagWell { get; init; }
    public Node3D? Stock { get; init; }
    public Node3D? Magazine { get; init; }
    /// <summary>0 = holstered (on the back / thigh), 1 = in the hands.</summary>
    public float Drawn { get; set; }

    public bool IsRifle => Definition.Class == WeaponClass.Rifle;

    public static WeaponView Load(string path, WeaponDefinition definition, Node parent)
    {
        var root = GD.Load<PackedScene>(path).Instantiate<Node3D>();
        root.Name = definition.Name;
        root.TopLevel = true;
        parent.AddChild(root);
        Node3D Find(string name) => root.FindChild(name, true, false) as Node3D ?? throw new InvalidOperationException($"{path}: no '{name}' node");
        return new WeaponView
        {
            Definition = definition, Root = root,
            Muzzle = Find("Muzzle"), GripR = Find("GripR"), GripL = Find("GripL"), MagWell = Find("MagWell"),
            Stock = root.FindChild("Stock", true, false) as Node3D,
            Magazine = root.FindChild("Magazine", true, false) as Node3D,
        };
    }
}

/// <summary>
/// Holds the weapons on the character, applied after the animation each frame (child of the
/// Skeleton3D, after the other modifiers):
/// 1. places each weapon: in the hands in the current carry pose (aim / ready / high ready /
///    sprint, blended), or holstered (rifle slung on the back, pistol on the right thigh);
/// 2. bends the spine with the aim pitch;
/// 3. moves the arms onto the weapon's grips (two-bone IK: shoulder + elbow, then the hand's
///    orientation), including the procedural reload (support hand: magazine out, new
///    magazine from the pouch, in) and drawing / holstering.
/// The arms of the animation clip are replaced; the rest of the body keeps animating.
/// </summary>
public partial class WeaponRig : SkeletonModifier3D
{
    /// <summary>The character root (its basis gives forward / right / up).</summary>
    public Node3D Body { get; set; } = null!;
    public List<WeaponView> Weapons { get; } = new();
    public int ActiveIndex { get; set; }
    public WeaponView? Active => ActiveIndex >= 0 && ActiveIndex < Weapons.Count ? Weapons[ActiveIndex] : null;

    public CarryMode Mode { get; set; } = CarryMode.Ready;
    /// <summary>World point the weapon points at in the Aim pose.</summary>
    public Vector3 AimPoint { get; set; }
    /// <summary>Reload progress 0..1, or negative when not reloading.</summary>
    public float Reload { get; set; } = -1f;
    public bool ReloadFromEmpty { get; set; }
    /// <summary>Visual recoil (0..1, decays): weapon pushed back and muzzle up.</summary>
    public float Kick { get; set; }
    /// <summary>0 = on the feet, 1 = lying prone (eases through going prone / getting up).</summary>
    public float Prone { get; set; }
    /// <summary>Crawling: the arms play the crawl clip and the weapon rides in the right hand.</summary>
    public bool Crawling { get; set; }
    private float _crawl;
    /// <summary>Hand IK on/off (debug).</summary>
    public bool HandIK { get; set; } = true;
    public float PoseSharpness { get; set; } = 14f;
    /// <summary>Share of the aim pitch taken by the spine (the arms do the rest).</summary>
    public float SpinePitchShare { get; set; } = 0.5f;
    /// <summary>Upper body turned toward the right with a rifle (bladed stance, degrees), so the
    /// support hand reaches the handguard.</summary>
    public float RifleBlade { get; set; } = 18f;
    /// <summary>Largest collarbone swing (degrees) when an arm can't otherwise reach.</summary>
    public float MaxShoulderReach { get; set; } = 25f;

    /// <summary>Fine-tuning of the hand placement (debug sliders), metres along the weapon.</summary>
    public float HandOutset { get; set; } = 0.03f;
    public float PalmLength { get; set; } = 0.075f;

    /// <summary>Called when the old magazine leaves the hand during a reload (to spawn a falling copy).</summary>
    public event Action<WeaponView, Transform3D>? MagazineDropped;

    /// <summary>World positions after this frame's placement (reading poses outside a modifier gives the un-animated pose).</summary>
    public Vector3 RightShoulderWorld { get; private set; }
    public Vector3 HipsWorld { get; private set; }
    public Vector3 RightWristWorld { get; private set; }
    public Vector3 LeftWristWorld { get; private set; }

    private readonly float[] _weights = new float[4];
    private int _rArm = -1, _rFore, _rHand, _lArm, _lFore, _lHand, _rClav, _lClav, _spineLow, _spineHigh, _hips, _rUpLeg, _rLeg;
    private Basis _rHandRest, _lHandRest;
    private Vector3 _rFingerRest, _lFingerRest;
    private float _lastReload = -1f;
    private bool _magOut;

    public override void _ProcessModificationWithDelta(double delta)
    {
        var skeleton = GetSkeleton();
        if (skeleton == null || Body == null || !Init(skeleton))
            return;
        var dt = (float)delta;
        var toWorld = skeleton.GlobalTransform;
        var cb = Body.GlobalBasis.Orthonormalized();
        var cf = -cb.Z; var cr = cb.X; var cu = cb.Y;

        // Carry pose weights ease toward the current mode.
        var k = 1f - Mathf.Exp(-PoseSharpness * dt);
        for (var i = 0; i < _weights.Length; i++)
            _weights[i] = Mathf.Lerp(_weights[i], i == (int)Mode ? 1f : 0f, k);

        var active = Active;
        var aimW = _weights[(int)CarryMode.Aim] * (active != null ? active.Drawn : 0f) * (1f - Prone);
        _crawl = Mathf.MoveToward(_crawl, Crawling && Reload < 0f && Prone > 0.99f ? 1f : 0f, dt * 4f);

        // 1a. Bladed stance with a rifle: turn the chest a little to the right.
        if (active != null && active.IsRifle && RifleBlade > 0f)
        {
            var bladeW = Smooth(active.Drawn) * (1f - Prone);
            var upAxis = (toWorld.Basis.Inverse() * cu).Normalized();
            var yaw = -Mathf.DegToRad(RifleBlade) * bladeW * (1f - 0.5f * _weights[(int)CarryMode.Sprint]);
            RotateBoneGlobal(skeleton, _spineLow, new Quaternion(upAxis, yaw * 0.5f));
            RotateBoneGlobal(skeleton, _spineHigh, new Quaternion(upAxis, yaw * 0.5f));
        }

        // 1b. Spine follows the aim pitch (only while pointing the weapon).
        if (aimW > 0.01f)
        {
            var chest = toWorld * skeleton.GetBoneGlobalPose(_spineHigh).Origin;
            var d = (AimPoint - chest).Normalized();
            var pitch = Mathf.Asin(Mathf.Clamp(d.Dot(cu), -1f, 1f)) * SpinePitchShare * aimW;
            var axis = (toWorld.Basis.Inverse() * cr).Normalized();
            RotateBoneGlobal(skeleton, _spineLow, new Quaternion(axis, pitch * 0.5f));
            RotateBoneGlobal(skeleton, _spineHigh, new Quaternion(axis, pitch * 0.5f));
        }

        var shoulderR = toWorld * skeleton.GetBoneGlobalPose(_rArm).Origin;
        var shoulderL = toWorld * skeleton.GetBoneGlobalPose(_lArm).Origin;
        RightShoulderWorld = shoulderR;
        HipsWorld = toWorld * skeleton.GetBoneGlobalPose(_hips).Origin;
        var center = (shoulderR + shoulderL) / 2f;

        // 2. Place every weapon: holster pose blended toward the hands by how far it is drawn.
        foreach (var w in Weapons)
        {
            var holster = HolsterPose(skeleton, toWorld, w, cf, cr, cu);
            var t = w == active ? Smooth((w.Drawn - 0.3f) / 0.7f) : Smooth(w.Drawn);
            if (t <= 0.001f)
            {
                w.Root.GlobalTransform = holster;
                continue;
            }
            var hands = HandsPose(w, shoulderR, center, cf, cr, cu);
            if (w == active && _crawl > 0.001f)
            {
                var held = InRightHand(skeleton, toWorld);
                if (held.IsFinite())
                    hands = Blend(hands, held, Smooth(_crawl));
            }
            w.Root.GlobalTransform = Blend(holster, hands, t);
        }

        // 3. Arms onto the grips.
        RightWristWorld = toWorld * skeleton.GetBoneGlobalPose(_rHand).Origin;
        LeftWristWorld = toWorld * skeleton.GetBoneGlobalPose(_lHand).Origin;
        if (!HandIK || active == null || active.Drawn <= 0.001f)
        {
            UpdateMagazine(active);
            return;
        }
        var wb = active.Root.GlobalBasis.Orthonormalized();
        var free = 1f - Smooth(_crawl); // crawling: the clip moves the arms
        var rightWeight = Mathf.Clamp(active.Drawn / 0.3f, 0f, 1f) * free;
        var leftWeight = Mathf.Clamp((active.Drawn - 0.8f) / 0.2f, 0f, 1f) * free;

        // Right hand: palm against the right side of the grip, fingers forward-down along it.
        var rf = (wb * new Vector3(0, -0.5f, -0.85f)).Normalized();
        var rn = (wb * Vector3.Left).Normalized();
        var rWrist = active.GripR.GlobalPosition - rn * HandOutset - rf * PalmLength;
        SolveArm(skeleton, toWorld, _rClav, _rArm, _rFore, _rHand, rWrist, rf, rn, _rHandRest, _rFingerRest, -cu + cr * 0.5f - cf * 0.2f, rightWeight);

        // Support hand: on the handguard (rifle) or wrapped over the right hand (pistol), or
        // busy with the magazine during a reload.
        var lf = (wb * (active.IsRifle ? new Vector3(0, -0.25f, -1f) : new Vector3(0, -0.5f, -0.85f))).Normalized();
        var ln = (wb * Vector3.Right).Normalized();
        var lTarget = active.GripL.GlobalPosition - ln * HandOutset;
        if (Reload >= 0f)
            lTarget = ReloadHand(active, skeleton, toWorld, lTarget, wb, cf, cr, cu);
        var lWrist = lTarget - lf * PalmLength;
        SolveArm(skeleton, toWorld, _lClav, _lArm, _lFore, _lHand, lWrist, lf, ln, _lHandRest, _lFingerRest, -cu - cr * 0.5f - cf * 0.2f, leftWeight);
        RightWristWorld = toWorld * skeleton.GetBoneGlobalPose(_rHand).Origin;
        LeftWristWorld = toWorld * skeleton.GetBoneGlobalPose(_lHand).Origin;
        UpdateMagazine(active); // after the IK, so the magazine follows this frame's hand
    }

    // ---------------------------------------------------------------- poses

    /// <summary>How far in front of the right shoulder the muzzle reaches in the aim pose (m),
    /// plus a safety margin so the muzzle never touches a wall.</summary>
    public static float AimReach(WeaponView w, float margin = 0.08f) => w.IsRifle
        ? 0.08f + (w.Muzzle.Position - (w.Stock?.Position ?? new Vector3(0, 0.07f, 0.3f))).Length() + margin
        : 0.5f + w.Muzzle.Position.Length() + margin;

    private Transform3D HandsPose(WeaponView w, Vector3 shoulderR, Vector3 center, Vector3 cf, Vector3 cr, Vector3 cu)
    {
        Transform3D? sum = null;
        var total = 0f;
        for (var i = 0; i < _weights.Length; i++)
        {
            if (_weights[i] < 0.001f) continue;
            var pose = CarryPose(w, (CarryMode)i, shoulderR, center, cf, cr, cu);
            total += _weights[i];
            sum = sum == null ? pose : Blend(sum.Value, pose, _weights[i] / total);
        }
        var result = sum ?? CarryPose(w, CarryMode.Ready, shoulderR, center, cf, cr, cu);

        // Reload: roll the weapon toward the support hand and bring it in a little.
        if (Reload >= 0f)
        {
            var r = Mathf.Sin(Mathf.Clamp(Reload / 0.95f, 0f, 1f) * Mathf.Pi);
            var b = result.Basis.Orthonormalized();
            var roll = new Basis(-b.Z.Normalized(), Mathf.DegToRad(-28f * r)) * new Basis(b.X.Normalized(), Mathf.DegToRad(12f * r));
            result = new Transform3D(roll * b, result.Origin - cf * 0.06f * r - cu * 0.04f * r);
        }
        // Recoil: pushed back along the bore, muzzle up.
        if (Kick > 0.001f)
        {
            var b = result.Basis.Orthonormalized();
            var up = new Basis(b.X.Normalized(), Mathf.DegToRad((w.IsRifle ? 3f : 9f) * Kick));
            result = new Transform3D(up * b, result.Origin + b.Z.Normalized() * (w.IsRifle ? 0.035f : 0.03f) * Kick);
        }
        return result;
    }

    private Transform3D CarryPose(WeaponView w, CarryMode mode, Vector3 shoulderR, Vector3 center, Vector3 cf, Vector3 cr, Vector3 cu)
    {
        if (Prone <= 0.001f)
            return StandingPose(w, mode, shoulderR, center, cf, cr, cu);
        var prone = PronePose(w, mode, shoulderR, center, cf, cr, cu);
        return Prone >= 0.999f ? prone : Blend(StandingPose(w, mode, shoulderR, center, cf, cr, cu), prone, Smooth(Prone));
    }

    /// <summary>Lying prone: rifle stock at the shoulder pointing forward along the ground,
    /// pistol held out in front of the face with both hands.</summary>
    private Transform3D PronePose(WeaponView w, CarryMode mode, Vector3 shoulderR, Vector3 center, Vector3 cf, Vector3 cr, Vector3 cu)
    {
        Vector3 Dir(float downDeg, float leftDeg) =>
            (new Basis(cu, Mathf.DegToRad(leftDeg)) * new Basis(cr, Mathf.DegToRad(-downDeg)) * cf).Normalized();
        if (w.IsRifle)
        {
            var stock = shoulderR - cr * 0.04f + cf * 0.06f + cu * 0.02f;
            var dir = mode switch
            {
                CarryMode.Aim => (AimPoint - stock).Normalized(),
                CarryMode.High => Dir(-35f, 0f),
                _ => Dir(6f, 4f),
            };
            var basis = Look(dir, cu);
            return new Transform3D(basis, stock - basis * (w.Stock?.Position ?? new Vector3(0, 0.07f, 0.3f)));
        }
        Vector3 grip, pdir;
        switch (mode)
        {
            case CarryMode.Aim:
                pdir = (AimPoint - (center + cf * 0.4f)).Normalized();
                grip = center + pdir * 0.4f;
                break;
            case CarryMode.High:
                grip = center + cf * 0.22f + cu * 0.06f;
                pdir = Dir(-30f, 0f);
                break;
            default:
                grip = center + cf * 0.34f - cu * 0.06f;
                pdir = Dir(10f, 0f);
                break;
        }
        return new Transform3D(Look(pdir, cu), grip);
    }

    /// <summary>Weapon held in the animated right hand (grip in the palm, muzzle along the
    /// fingers), the inverse of the hand placement used by the IK.</summary>
    private Transform3D InRightHand(Skeleton3D skeleton, Transform3D toWorld)
    {
        var pose = skeleton.GetBoneGlobalPose(_rHand);
        var r = pose.Basis.Orthonormalized() * _rHandRest.Inverse();
        var f = (toWorld.Basis * (r * _rFingerRest)).Normalized();
        var n = (toWorld.Basis * (r * Vector3.Down)).Normalized();
        var x = -n;
        f = (f - x * f.Dot(x)).Normalized();
        var g = x.Cross(f).Normalized();
        // IK: fingers = basis * (0, -0.5, -0.85), palm = basis * Left.
        const float fy = -0.507f, fz = -0.862f;
        var y = (fy * f + -fz * g).Normalized();
        var z = (fz * f + fy * g).Normalized();
        var wrist = toWorld * pose.Origin;
        var grip = wrist + n * HandOutset + f * PalmLength;
        return new Transform3D(new Basis(x, y, z), grip);
    }

    private Transform3D StandingPose(WeaponView w, CarryMode mode, Vector3 shoulderR, Vector3 center, Vector3 cf, Vector3 cr, Vector3 cu)
    {
        Vector3 Dir(float downDeg, float leftDeg) =>
            (new Basis(cu, Mathf.DegToRad(leftDeg)) * new Basis(cr, Mathf.DegToRad(-downDeg)) * cf).Normalized();

        if (w.IsRifle)
        {
            Vector3 stock, dir;
            switch (mode)
            {
                case CarryMode.Aim:
                    stock = shoulderR - cr * 0.06f + cf * 0.05f + cu * 0.02f;
                    dir = (AimPoint - stock).Normalized();
                    break;
                case CarryMode.High:
                    stock = shoulderR - cr * 0.1f - cu * 0.3f + cf * 0.12f;
                    dir = Dir(-62f, 8f);
                    break;
                case CarryMode.Sprint:
                    stock = shoulderR - cu * 0.12f + cf * 0.06f;
                    dir = Dir(42f, 35f);
                    break;
                default:
                    stock = shoulderR - cr * 0.1f - cu * 0.1f + cf * 0.04f;
                    dir = Dir(35f, 15f);
                    break;
            }
            var basis = Look(dir, cu);
            var stockLocal = w.Stock?.Position ?? new Vector3(0, 0.07f, 0.3f);
            return new Transform3D(basis, stock - basis * stockLocal);
        }
        else
        {
            Vector3 grip, dir;
            switch (mode)
            {
                case CarryMode.Aim:
                    grip = center + cf * 0.46f - cu * 0.07f;
                    dir = (AimPoint - grip).Normalized();
                    grip = center + dir * 0.46f - cu * 0.07f;
                    break;
                case CarryMode.High:
                    grip = center + cf * 0.2f - cu * 0.14f;
                    dir = Dir(10f, 0f);
                    break;
                default: // ready and sprint
                    grip = center + cf * 0.3f - cu * 0.3f + cr * 0.02f;
                    dir = Dir(50f, 5f);
                    break;
            }
            return new Transform3D(Look(dir, cu), grip); // pistol origin = right-hand grip
        }
    }

    /// <summary>Rifle slung diagonally across the back; pistol in a holster on the right thigh.</summary>
    private Transform3D HolsterPose(Skeleton3D skeleton, Transform3D toWorld, WeaponView w, Vector3 cf, Vector3 cr, Vector3 cu)
    {
        // The body's own frame: lying prone, its "up" (toward the head) is forward and its
        // front faces the ground, so the holsters lie down with it.
        if (Prone > 0.001f)
        {
            var pr = Smooth(Prone);
            var bodyUp = cu.Slerp(cf, pr).Normalized();
            var bodyFront = cf.Slerp(-cu, pr).Normalized();
            cu = bodyUp; cf = bodyFront;
        }
        if (w.IsRifle)
        {
            var back = toWorld * skeleton.GetBoneGlobalPose(_spineHigh).Origin;
            var dir = (-cu * 0.72f + cr * 0.62f).Normalized(); // muzzle down toward the right hip
            var basis = Look(dir, -cf);                          // top of the weapon faces backward
            var lie = Prone > 0.001f ? Smooth(Prone) : 0f;
            var mid = back - cf * (0.15f - 0.11f * lie) - cu * 0.08f; // lying: closer to the back
            // Origin is the grip; put the middle of the weapon on the back.
            return new Transform3D(basis, mid - basis * new Vector3(0, 0.06f, -0.12f));
        }
        var hip = toWorld * skeleton.GetBoneGlobalPose(_rUpLeg).Origin;
        var knee = toWorld * skeleton.GetBoneGlobalPose(_rLeg).Origin;
        var down = (knee - hip).Normalized();
        var pos = hip + down * 0.2f + cr * 0.11f;
        // Muzzle down, top of the slide facing forward (grip points back, ready to draw).
        return new Transform3D(Look(down, cf), pos);
    }

    // ---------------------------------------------------------------- reload

    /// <summary>Support-hand target during a reload, and the magazine choreography.
    /// Phases (fraction of the reload): to the magazine, pull it out and drop it, to the pouch,
    /// back with a new one, insert (seated at 0.7 = WeaponDefinition.InsertAt), bolt / slide
    /// on an empty reload, back to the grip.</summary>
    private Vector3 ReloadHand(WeaponView w, Skeleton3D skeleton, Transform3D toWorld, Vector3 grip, Basis wb, Vector3 cf, Vector3 cr, Vector3 cu)
    {
        var p = Reload;
        var well = w.MagWell.GlobalPosition - (wb * Vector3.Right) * HandOutset;
        var below = well - wb.Y.Normalized() * (w.IsRifle ? 0.17f : 0.09f);
        var hips = toWorld * skeleton.GetBoneGlobalPose(_hips).Origin;
        var pouch = hips - cr * 0.12f + cf * 0.14f + cu * 0.02f;
        var bolt = w.IsRifle ? w.MagWell.GlobalPosition + wb.Y.Normalized() * 0.05f - (wb * Vector3.Right) * 0.05f
                             : w.Muzzle.GlobalPosition.Lerp(w.GripR.GlobalPosition, 0.75f) + wb.Y.Normalized() * 0.05f - (wb * Vector3.Right) * 0.03f;

        Vector3 Seg(float a, float b, Vector3 from, Vector3 to) => from.Lerp(to, Smooth((p - a) / (b - a)));
        if (p < 0.12f) return Seg(0f, 0.12f, grip, well);
        if (p < 0.25f) return Seg(0.12f, 0.25f, well, below);
        if (p < 0.42f) return Seg(0.25f, 0.42f, below, pouch);
        if (p < 0.5f) return pouch;
        if (p < 0.64f) return Seg(0.5f, 0.64f, pouch, below);
        if (p < 0.7f) return Seg(0.64f, 0.7f, below, well);
        if (ReloadFromEmpty)
        {
            if (p < 0.8f) return Seg(0.7f, 0.8f, well, bolt);
            if (p < 0.86f) return Seg(0.8f, 0.86f, bolt, bolt + (wb * Vector3.Back).Normalized() * 0.04f); // slap the bolt / rack the slide
            return Seg(0.86f, 1f, bolt, grip);
        }
        return Seg(0.7f, 0.9f, well, grip);
    }

    /// <summary>Magazine follows the support hand while out of the weapon; the old one is dropped.</summary>
    private void UpdateMagazine(WeaponView? w)
    {
        foreach (var other in Weapons)
            if (other != w && other.Magazine != null)
            {
                other.Magazine.Transform = Transform3D.Identity;
                other.Magazine.Visible = true;
            }
        if (w?.Magazine == null)
            return;
        var p = Reload;
        if (p < 0f)
        {
            w.Magazine.Transform = Transform3D.Identity;
            w.Magazine.Visible = true;
            _magOut = false;
            _lastReload = p;
            return;
        }
        if (p < 0.12f)
        {
            w.Magazine.Transform = Transform3D.Identity;
            w.Magazine.Visible = true;
        }
        else if (p < 0.25f)
        {
            // Pulled straight down out of the well.
            var t = Smooth((p - 0.12f) / 0.13f);
            w.Magazine.Transform = new Transform3D(Basis.Identity, Vector3.Down * (w.IsRifle ? 0.17f : 0.09f) * t);
            w.Magazine.Visible = true;
            _magOut = true;
        }
        else if (p < 0.42f)
        {
            if (_magOut && _lastReload < 0.25f)
                MagazineDropped?.Invoke(w, w.Magazine.GlobalTransform);
            _magOut = false;
            w.Magazine.Visible = false; // hand empty on the way to the pouch
        }
        else if (p < 0.7f)
        {
            // New magazine in the hand (top at the palm), then slid into the well over the
            // insert so it never jumps into place.
            w.Magazine.Visible = true;
            var wb = w.Root.GlobalBasis.Orthonormalized();
            var hand = LeftWristWorld + (wb * new Vector3(0, -0.5f, -0.85f)).Normalized() * PalmLength;
            var top = hand + wb.Y * 0.05f;
            var held = new Transform3D(wb, top - wb * w.MagWell.Position);
            var seated = w.Magazine.GetParentNode3D().GlobalTransform;
            var t = Smooth((p - 0.6f) / 0.1f);
            w.Magazine.GlobalTransform = held.InterpolateWith(seated, t);
        }
        else
        {
            w.Magazine.Transform = Transform3D.Identity;
            w.Magazine.Visible = true;
        }
        _lastReload = p;
    }

    // ---------------------------------------------------------------- IK

    /// <summary>Two-bone arm IK: shoulder + elbow reach the wrist target, elbow toward the pole
    /// direction, then the hand turns to the given finger / palm directions.</summary>
    private void SolveArm(Skeleton3D skeleton, Transform3D toWorld, int clav, int arm, int fore, int hand, Vector3 wristWorld,
        Vector3 fingers, Vector3 palm, Basis handRest, Vector3 fingerRest, Vector3 poleDir, float weight)
    {
        if (weight <= 0.001f)
            return;
        var toSkel = toWorld.AffineInverse();
        var sb = toSkel.Basis;
        var shoulder = skeleton.GetBoneGlobalPose(arm).Origin;
        var elbow = skeleton.GetBoneGlobalPose(fore).Origin;
        var wrist = skeleton.GetBoneGlobalPose(hand).Origin;
        var animHand = skeleton.GetBoneGlobalPose(hand).Basis.GetRotationQuaternion();
        var target = wrist.Lerp(toSkel * wristWorld, weight);

        var a = shoulder.DistanceTo(elbow);
        var b = elbow.DistanceTo(wrist);

        // Out of reach: swing the collarbone toward the target (shoulder comes forward).
        var over = shoulder.DistanceTo(target) - (a + b) * 0.98f;
        if (over > 0f && clav >= 0)
        {
            var root = skeleton.GetBoneGlobalPose(clav).Origin;
            var len = root.DistanceTo(shoulder);
            if (len > 0.01f)
            {
                var from = shoulder - root;
                var to = target - root;
                var axis = from.Cross(to);
                if (axis.LengthSquared() > 1e-10f)
                {
                    var angle = Mathf.Min(Mathf.Min(over / len, from.AngleTo(to)), Mathf.DegToRad(MaxShoulderReach));
                    RotateBoneGlobal(skeleton, clav, new Quaternion(axis.Normalized(), angle));
                    shoulder = skeleton.GetBoneGlobalPose(arm).Origin;
                    elbow = skeleton.GetBoneGlobalPose(fore).Origin;
                    wrist = skeleton.GetBoneGlobalPose(hand).Origin;
                }
            }
        }
        var toTarget = target - shoulder;
        var c = Mathf.Clamp(toTarget.Length(), Mathf.Abs(a - b) + 1e-3f, a + b - 1e-3f);
        var dir = toTarget.Normalized();
        var pole = (sb * poleDir).Normalized();
        var bendDir = (pole - dir * pole.Dot(dir));
        if (bendDir.LengthSquared() < 1e-6f)
            bendDir = (elbow - shoulder) - dir * (elbow - shoulder).Dot(dir);
        bendDir = bendDir.Normalized();
        // Elbow position from the law of cosines.
        var along = (a * a - b * b + c * c) / (2f * c);
        var up = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
        var wantElbow = shoulder + dir * along + bendDir * up;

        Swing(skeleton, arm, elbow - shoulder, wantElbow - shoulder);
        var newElbow = skeleton.GetBoneGlobalPose(fore).Origin;
        var newWrist = skeleton.GetBoneGlobalPose(hand).Origin;
        Swing(skeleton, fore, newWrist - newElbow, shoulder + dir * c - newElbow);

        // Hand orientation: rest frame (fingers along the arm, palm down) turned onto the target frame.
        var f = (sb * fingers).Normalized();
        var n = (sb * palm).Normalized();
        var restFrame = Frame(fingerRest, Vector3.Down);
        var wantFrame = Frame(f, n);
        var want = (wantFrame * restFrame.Inverse() * handRest).GetRotationQuaternion();
        var rot = animHand.Slerp(want, weight);
        var parentRot = skeleton.GetBoneGlobalPose(fore).Basis.GetRotationQuaternion();
        skeleton.SetBonePoseRotation(hand, (parentRot.Inverse() * rot).Normalized());
    }

    private static Basis Frame(Vector3 forward, Vector3 normal)
    {
        var x = forward.Normalized();
        var y = (normal - x * normal.Dot(x)).Normalized();
        return new Basis(x, y, x.Cross(y));
    }

    private static void Swing(Skeleton3D skeleton, int bone, Vector3 from, Vector3 to)
    {
        var axis = from.Cross(to);
        if (axis.LengthSquared() < 1e-12f)
            return;
        RotateBoneGlobal(skeleton, bone, new Quaternion(axis.Normalized(), from.AngleTo(to)));
    }

    private static void RotateBoneGlobal(Skeleton3D skeleton, int bone, Quaternion rotation)
    {
        var global = skeleton.GetBoneGlobalPose(bone).Basis.GetRotationQuaternion();
        var parent = skeleton.GetBoneParent(bone);
        var parentRot = parent >= 0 ? skeleton.GetBoneGlobalPose(parent).Basis.GetRotationQuaternion() : Quaternion.Identity;
        skeleton.SetBonePoseRotation(bone, (parentRot.Inverse() * (rotation * global)).Normalized());
    }

    // ---------------------------------------------------------------- helpers

    private static Basis Look(Vector3 forward, Vector3 up)
    {
        if (Mathf.Abs(forward.Normalized().Dot(up.Normalized())) > 0.995f)
            up = up.Cross(Vector3.Right).LengthSquared() > 0.01f ? up.Cross(Vector3.Right) : Vector3.Forward;
        return Basis.LookingAt(forward, up);
    }

    private static Transform3D Blend(Transform3D a, Transform3D b, float t)
    {
        var qa = a.Basis.Orthonormalized().GetRotationQuaternion();
        var qb = b.Basis.Orthonormalized().GetRotationQuaternion();
        return new Transform3D(new Basis(qa.Slerp(qb, t)), a.Origin.Lerp(b.Origin, t));
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private bool Init(Skeleton3D s)
    {
        if (_rArm >= 0)
            return true;
        _rClav = s.FindBone("RightShoulder"); _lClav = s.FindBone("LeftShoulder");
        _rArm = s.FindBone("RightArm"); _rFore = s.FindBone("RightForeArm"); _rHand = s.FindBone("RightHand");
        _lArm = s.FindBone("LeftArm"); _lFore = s.FindBone("LeftForeArm"); _lHand = s.FindBone("LeftHand");
        _spineLow = s.FindBone("Spine01"); _spineHigh = s.FindBone("Spine");
        _hips = s.FindBone("Hips"); _rUpLeg = s.FindBone("RightUpLeg"); _rLeg = s.FindBone("RightLeg");
        if (_rArm < 0 || _rFore < 0 || _rHand < 0 || _lArm < 0 || _lFore < 0 || _lHand < 0 || _spineLow < 0 || _spineHigh < 0 || _hips < 0 || _rUpLeg < 0 || _rLeg < 0)
        {
            GD.PushWarning("[WeaponRig] skeleton is missing arm/spine bones");
            _rArm = -1;
            return false;
        }
        _rHandRest = s.GetBoneGlobalRest(_rHand).Basis.Orthonormalized();
        _lHandRest = s.GetBoneGlobalRest(_lHand).Basis.Orthonormalized();
        _rFingerRest = (s.GetBoneGlobalRest(_rHand).Origin - s.GetBoneGlobalRest(_rFore).Origin).Normalized();
        _lFingerRest = (s.GetBoneGlobalRest(_lHand).Origin - s.GetBoneGlobalRest(_lFore).Origin).Normalized();
        return true;
    }
}
