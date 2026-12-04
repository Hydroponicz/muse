using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Muse.Characters;

public enum ModelStance
{
    Stand,
    Crouch,
    Slide,
    /// <summary>On the ground: plays the collapse once, then the downed loop.</summary>
    Down,
    /// <summary>Kneeling, treating a casualty.</summary>
    Treat,
    /// <summary>Dropping to the ground (timed by <see cref="CharacterModel.TransitionSeconds"/>).</summary>
    GoingProne,
    /// <summary>Lying prone: idle / crawl blended by speed.</summary>
    Prone,
    /// <summary>Getting up from prone, to standing or (<see cref="CharacterModel.GetUpToCrouch"/>) a crouch.</summary>
    GettingUp,
}

/// <summary>
/// A rigged character model plus its animation set. Builds an AnimationTree that
/// blends locomotion clips by ground speed (scaling playback so feet match the
/// movement), cross-fades between standing / crouching / sliding, and restarts the
/// slide each time it begins. Feed it <see cref="Speed"/> and <see cref="Stance"/>
/// every frame.
/// </summary>
public partial class CharacterModel : Node3D
{
    public const string Library = "clips";

    public string ModelPath { get; init; } = "res://assets/characters/soldier.glb";
    public IReadOnlyList<ClipInfo> Clips { get; init; } = SoldierClips.All;

    /// <summary>Horizontal speed in m/s.</summary>
    public float Speed { get; set; }

    /// <summary>Velocity relative to the character's facing (x = right, y = forward), m/s.</summary>
    public Vector2 LocalVelocity { get; set; }

    /// <summary>Use the directional set (walk / backpedal / strafes) instead of forward locomotion,
    /// e.g. while aiming. Blends smoothly.</summary>
    public bool Directional { get; set; }

    /// <summary>Speed at which the directional clips sit in the blend (walking pace).</summary>
    public float DirectionalSpeed { get; set; } = 1.4f;
    private float _directionalMix;
    private bool _hasDirectional;
    public ModelStance Stance { get; set; } = ModelStance.Stand;
    /// <summary>Dead: hold still where the character fell (no breathing).</summary>
    public bool Lifeless { get; set; }
    public float CrossFade { get; set; } = 0.2f;

    /// <summary>How long a slide lasts in gameplay; the slide clip is sped up/slowed to fit.</summary>
    public float SlideDuration { get; set; } = 0.9f;

    /// <summary>Gameplay length of the current going-prone / getting-up transition.</summary>
    public float TransitionSeconds { get; set; } = 1f;
    public bool GetUpToCrouch { get; set; }
    /// <summary>Share of each clip used: going prone is on the ground by the middle of its clip;
    /// getting up reaches a crouch around the middle and standing near the end.</summary>
    public const float GoingPronePortion = 0.55f, GetUpCrouchPortion = 0.5f, GetUpStandPortion = 0.92f;
    /// <summary>The going-prone clip starts standing; the character is already crouched by then, so
    /// it starts this far in (bent over at about crouch height) instead of popping up first.</summary>
    public const float GoingProneStart = 0.2f;
    /// <summary>Longer blend in and out of the prone transitions (the clips don't start / end
    /// exactly in the neighbouring poses).</summary>
    public float ProneCrossFade { get; set; } = 0.35f;
    private float _goingProneLength, _exitingProneLength;
    private bool _hasProne;
    private readonly List<(float Speed, float Native)> _pronePoints = new();
    private AnimationNodeTransition? _stanceNode;

    private static readonly (string Node, string Clip)[] ReactionClips =
    {
        ("react_flinch", SoldierClips.HitFlinch), ("react_leg", SoldierClips.HitLeg), ("react_stagger", SoldierClips.HitStagger),
    };
    private readonly List<string> _reactionNodes = new();
    private float _reactionMix, _reactionLeft;
    private readonly Dictionary<string, float> _reactionLengths = new();
    /// <summary>Share of each meshy reaction clip used (the end is a held standing pose).</summary>
    public const float ReactionClipPortion = 0.75f;

    /// <summary>How much of the hit-reaction clips shows (0 = procedural jolt only).</summary>
    public float ReactionClipWeight { get; set; } = 0.7f;
    /// <summary>Playback speed of the hit-reaction clips (authored slow, ~3 s).</summary>
    public float ReactionClipSpeed { get; set; } = 1.7f;

    /// <summary>Play a hit-reaction clip ("react_flinch", "react_leg", "react_stagger") if it exists.
    /// Only on the feet; a new reaction replaces the one playing.</summary>
    public bool PlayReactionClip(string node)
    {
        if (Tree == null || !_reactionNodes.Contains(node) || Stance is not (ModelStance.Stand or ModelStance.Crouch))
            return false;
        foreach (var n in _reactionNodes)
            if (n != node)
                Tree.Set($"parameters/{n}_shot/request", (int)AnimationNodeOneShot.OneShotRequest.FadeOut);
        Tree.Set($"parameters/{node}_shot/request", (int)AnimationNodeOneShot.OneShotRequest.Fire);
        var clip = Array.Find(ReactionClips, c => c.Node == node).Clip;
        _reactionLeft = _reactionLengths.GetValueOrDefault(clip, 1.5f) / Mathf.Max(ReactionClipSpeed, 0.1f);
        return true;
    }

    public Skeleton3D? Skeleton { get; private set; }
    public AnimationTree? Tree { get; private set; }
    public HeadClearanceModifier? Duck { get; private set; }
    public FootGroundingModifier? Grounding { get; private set; }
    public LowerBodyTwistModifier? Twist { get; private set; }
    public HitReactionModifier? Reactions { get; private set; }
    public RagdollModifier? Ragdoll { get; private set; }

    /// <summary>Largest leg turn (degrees) used for sideways movement while aiming.</summary>
    public float MaxTwist { get; set; } = 75f;

    /// <summary>How much of the movement angle the legs turn (1 = point straight along the
    /// movement; lower keeps the pelvis closer to the torso).</summary>
    public float TwistStrength { get; set; } = 0.6f;

    /// <summary>With strafe clips: largest leg turn on diagonals (degrees); none when moving
    /// straight sideways (the strafe clip covers that) or straight forward/back.</summary>
    public float DiagonalTwist { get; set; } = 20f;
    private bool _hasStrafes;
    public IReadOnlyCollection<string> LoadedClips => _loaded;

    /// <summary>Speeds where each standing locomotion clip sits in the blend (0 = idle).</summary>
    private readonly List<(float Speed, float Native)> _standPoints = new();
    private readonly List<(float Speed, float Native)> _crouchPoints = new();
    private readonly HashSet<string> _loaded = new();
    private float _slideLength;
    private bool _hasDown, _hasTreat;
    private float _downTime;
    private bool _groundingEnabled = true, _duckEnabled = true;

    /// <summary>Debug toggles for the procedural layers (respected while on the feet).</summary>
    public void SetGroundingEnabled(bool on) => _groundingEnabled = on;
    public void SetDuckEnabled(bool on) => _duckEnabled = on;
    private ModelStance? _appliedStance; // null = nothing requested yet (the transition node starts empty)

    public override void _Ready()
    {
        var model = GD.Load<PackedScene>(ModelPath).Instantiate<Node3D>();
        model.Name = "Model";
        // glTF characters face +Z; the game's forward is -Z.
        model.RotationDegrees = new Vector3(0, 180, 0);
        AddChild(model);

        Skeleton = model.FindChild("Skeleton3D", true, false) as Skeleton3D;
        if (Skeleton != null)
        {
            // Order matters: modifiers run in child order. Twist the legs first, then ground
            // the feet, then duck.
            Twist = new LowerBodyTwistModifier { Name = "LowerBodyTwist" };
            Skeleton.AddChild(Twist);
            Grounding = new FootGroundingModifier { Name = "FootGrounding" };
            Skeleton.AddChild(Grounding);
            Duck = new HeadClearanceModifier { Name = "HeadClearance" };
            Skeleton.AddChild(Duck);
            // Hit jolts on top of everything above; the ragdoll overrides all of it when dead.
            // (The weapon rig is added after these, so it follows.)
            Reactions = new HitReactionModifier { Name = "HitReactions", Body = this };
            Skeleton.AddChild(Reactions);
            Ragdoll = new RagdollModifier { Name = "Ragdoll", Model = this, Active = false };
            Skeleton.AddChild(Ragdoll);
        }
        var player = model.FindChild("AnimationPlayer", true, false) as AnimationPlayer;
        if (player == null)
        {
            player = new AnimationPlayer { Name = "AnimationPlayer" };
            model.AddChild(player);
        }
        player.AddAnimationLibrary(Library, LoadLibrary());

        Tree = new AnimationTree
        {
            Name = "AnimationTree",
            TreeRoot = BuildTree(),
            Active = true,
        };
        model.AddChild(Tree);
        // AnimationTree paths are relative to the player's root (the model root).
        Tree.RootNode = Tree.GetPathTo(model);
        Tree.AnimPlayer = Tree.GetPathTo(player);
    }

    public override void _Process(double delta)
    {
        if (Tree == null)
            return;

        // Procedural layers only make sense on the feet.
        var onFeet = Stance is ModelStance.Stand or ModelStance.Crouch or ModelStance.Slide;
        if (Grounding != null) Grounding.Active = onFeet && _groundingEnabled;
        if (Twist != null) Twist.Active = onFeet;
        if (Duck != null) Duck.Active = onFeet && _duckEnabled;
        if (_hasDown)
            Tree.Set("parameters/down_rate/scale", Lifeless && _downTime > 1.5f ? 0.0 : 1.0);
        if (Stance == ModelStance.Down)
            _downTime += (float)delta;

        if (Stance != _appliedStance)
        {
            if (Stance == ModelStance.Slide)
                Tree.Set("parameters/slide_seek/seek_request", 0.0);
            if (Stance == ModelStance.Down && _hasDown)
            {
                _downTime = 0f;
                Tree.Set("parameters/down_shot/request", (int)AnimationNodeOneShot.OneShotRequest.Fire);
            }
            if (_hasProne)
            {
                if (Stance == ModelStance.GoingProne)
                    Tree.Set("parameters/going_prone_seek/seek_request", _goingProneLength * GoingProneStart);
                if (Stance == ModelStance.GettingUp)
                    Tree.Set("parameters/exiting_prone_seek/seek_request", 0.0);
                var proneSwitch = Stance is ModelStance.GoingProne or ModelStance.Prone or ModelStance.GettingUp
                                  || _appliedStance is ModelStance.GoingProne or ModelStance.Prone or ModelStance.GettingUp;
                if (_stanceNode != null)
                    _stanceNode.XfadeTime = proneSwitch ? ProneCrossFade : CrossFade;
            }
            Tree.Set("parameters/stance/transition_request", StanceName(Stance));
            _appliedStance = Stance;
        }

        if (_reactionNodes.Count > 0)
        {
            // Off the feet the clips would fight the lying poses: fade them out.
            var onFeetNow = Stance is ModelStance.Stand or ModelStance.Crouch;
            _reactionLeft = Mathf.Max(0f, _reactionLeft - (float)delta);
            // Layer in fast when a clip starts; out over the clip's last 0.4 s (before the
            // one-shot itself fades to the layer's idle base).
            var target = onFeetNow && _reactionLeft > 0.4f ? ReactionClipWeight : 0f;
            _reactionMix = Mathf.MoveToward(_reactionMix, target, (float)delta * (target > _reactionMix ? 12f : 2.5f));
            Tree.Set("parameters/react_mix/blend_amount", _reactionMix);
            foreach (var n in _reactionNodes)
                Tree.Set($"parameters/{n}_rate/scale", ReactionClipSpeed);
        }

        if (_slideLength > 0f && SlideDuration > 0.05f)
            Tree.Set("parameters/slide_rate/scale", _slideLength / SlideDuration);

        ApplyLocomotion("stand", _standPoints);
        ApplyDirectional((float)delta);
        ApplyLocomotion("crouch", _crouchPoints);
        if (_hasProne)
        {
            ApplyLocomotion("prone", _pronePoints);
            var secs = Mathf.Max(TransitionSeconds, 0.1f);
            Tree.Set("parameters/going_prone_rate/scale", _goingProneLength * (GoingPronePortion - GoingProneStart) / secs);
            Tree.Set("parameters/exiting_prone_rate/scale", _exitingProneLength * (GetUpToCrouch ? GetUpCrouchPortion : GetUpStandPortion) / secs);
        }
    }

    private void ApplyLocomotion(string prefix, List<(float Speed, float Native)> points)
    {
        if (points.Count == 0)
            return;
        var maxSpeed = points[^1].Speed;
        var speed = Mathf.Clamp(Speed, 0f, maxSpeed);
        Tree!.Set($"parameters/{prefix}_blend/blend_position", speed);
        // Playback rate so the feet match the ground: actual speed / the blended clip's
        // authored speed. Faster than the fastest clip = play that clip faster.
        var native = NativeSpeedAt(points, speed);
        var scale = native > 0.05f ? Speed / native : 1f;
        Tree.Set($"parameters/{prefix}_rate/scale", Mathf.Clamp(scale, 0.4f, 2.2f));
    }

    private void ApplyDirectional(float dt)
    {
        if (!_hasDirectional)
            return;
        _directionalMix = Mathf.MoveToward(_directionalMix, Directional ? 1f : 0f, dt / Mathf.Max(CrossFade, 0.05f));
        Tree!.Set("parameters/dir_mix/blend_amount", _directionalMix);

        // Lower-body twist: legs turn toward the movement direction (forward walk or backpedal,
        // whichever is closer), the spine counter-turns so the chest keeps facing the aim.
        var v = LocalVelocity;
        var speed = v.Length();
        var twist = 0f;
        if (speed > 0.2f)
        {
            var angle = Mathf.RadToDeg(Mathf.Atan2(-v.X, v.Y)); // + = moving toward the character's left
            // Legs turn part of the way toward the movement (forward walk or backpedal,
            // whichever is closer); with strafe clips the rest is covered by blending them in.
            var legs = Mathf.Abs(angle) <= 95f ? angle : angle - 180f * Mathf.Sign(angle); // backpedal for rear half
            twist = Mathf.Clamp(legs * TwistStrength, -MaxTwist, MaxTwist);
        }
        if (Twist != null)
            Twist.TargetYaw = twist * _directionalMix;
        // Velocity as seen by the turned legs: mostly straight forward or straight back.
        var rad = Mathf.DegToRad(twist);
        v = new Vector2(v.X * Mathf.Cos(rad) + v.Y * Mathf.Sin(rad), -v.X * Mathf.Sin(rad) + v.Y * Mathf.Cos(rad));
        // Blend position: direction at the clips' gameplay pace (clamped to the edge of the space).
        if (_hasStrafes)
        {
            var p2 = v / DirectionalSpeed;
            if (p2.Length() > 1f) p2 = p2.Normalized();
            Tree.Set("parameters/dir_blend/blend_position", p2);
        }
        else
        {
            Tree.Set("parameters/dir_blend/blend_position", Mathf.Clamp(v.Y / DirectionalSpeed, -1f, 1f));
        }
        // Playback rate from the authored pace of the clips in this direction.
        if (speed > 0.05f)
        {
            var dir = v / speed;
            var fwd = Mathf.Max(0f, dir.Y);
            var back = Mathf.Max(0f, -dir.Y);
            var side = Mathf.Abs(dir.X);
            var sideNative = _hasStrafes ? Native(SoldierClips.StrafeLeft) : Native(SoldierClips.Walk);
            var native = (fwd * Native(SoldierClips.Walk) + back * Native(SoldierClips.WalkBack) + side * sideNative) / (fwd + back + side);
            Tree.Set("parameters/dir_rate/scale", Mathf.Clamp(speed / Mathf.Max(native, 0.1f), 0.4f, 2.4f));
        }
        else
        {
            Tree.Set("parameters/dir_rate/scale", 1f);
        }
    }

    private float Native(string clip) => Clips.FirstOrDefault(c => c.Name == clip)?.NativeSpeed ?? 1f;

    private static float NativeSpeedAt(List<(float Speed, float Native)> points, float speed)
    {
        for (var i = 1; i < points.Count; i++)
        {
            var (s0, n0) = points[i - 1];
            var (s1, n1) = points[i];
            if (speed <= s1)
            {
                var t = s1 > s0 ? (speed - s0) / (s1 - s0) : 1f;
                // Idle has no native speed: blending toward it keeps the moving clip's rate.
                if (n0 <= 0f) return n1;
                return Mathf.Lerp(n0, n1, t);
            }
        }
        return points[^1].Native;
    }

    private AnimationLibrary LoadLibrary()
    {
        var library = new AnimationLibrary();
        foreach (var clip in Clips)
        {
            if (!ResourceLoader.Exists(clip.Path))
                continue; // optional clip not made yet
            var scene = GD.Load<PackedScene>(clip.Path).Instantiate();
            var source = scene.FindChild("AnimationPlayer", true, false) as AnimationPlayer;
            var name = source?.GetAnimationList().FirstOrDefault();
            if (source == null || name == null)
            {
                GD.PushWarning($"[CharacterModel] No animation in {clip.Path}");
                scene.Free();
                continue;
            }
            var animation = (Animation)source.GetAnimation(name).Duplicate();
            animation.LoopMode = clip.Loop ? Animation.LoopModeEnum.Linear : Animation.LoopModeEnum.None;
            if (clip.Loop)
            {
                // The pipeline makes a loop's last key equal its first; end the clip exactly
                // there so the pose isn't held for an extra frame at every wrap.
                var lastKey = 0.0;
                for (var t = 0; t < animation.GetTrackCount(); t++)
                    if (animation.TrackGetKeyCount(t) > 0)
                        lastKey = System.Math.Max(lastKey, animation.TrackGetKeyTime(t, animation.TrackGetKeyCount(t) - 1));
                if (lastKey > 0.05)
                    animation.Length = (float)lastKey;
            }
            library.AddAnimation(clip.Name, animation);
            if (clip.Name is SoldierClips.HitFlinch or SoldierClips.HitLeg or SoldierClips.HitStagger)
            {
                // The meshy reactions are back to standing by ~75%; the rest is a held pose.
                animation.Length *= ReactionClipPortion;
                _reactionLengths[clip.Name] = (float)animation.Length;
            }
            if (clip.Name == SoldierClips.Slide)
                _slideLength = (float)animation.Length;
            if (clip.Name == SoldierClips.GoingProne)
                _goingProneLength = (float)animation.Length;
            if (clip.Name == SoldierClips.ExitingProne)
                _exitingProneLength = (float)animation.Length;
            _loaded.Add(clip.Name);
            scene.Free();
        }
        return library;
    }

    private AnimationRootNode BuildTree()
    {
        var root = new AnimationNodeBlendTree();

        // Standing locomotion: idle -> walk -> run -> sprint, whichever clips exist.
        var stand = BuildLocomotion(new[] { SoldierClips.Idle, SoldierClips.Walk, SoldierClips.Run, SoldierClips.Sprint }, _standPoints);
        root.AddNode("stand_blend", stand);
        root.AddNode("stand_rate", new AnimationNodeTimeScale());
        root.ConnectNode("stand_rate", 0, "stand_blend");

        // Directional set (aiming): walk forward / backpedal / strafes around idle.
        if (new[] { SoldierClips.WalkBack, SoldierClips.Walk, SoldierClips.Idle }.All(_loaded.Contains))
        {
            _hasDirectional = true;
            // Sync: these clips share stride timing (1 s strides, same starting foot), so keeping
            // them in lockstep makes diagonal blends plant matching feet together.
            AnimationRootNode dir;
            _hasStrafes = _loaded.Contains(SoldierClips.StrafeLeft) && _loaded.Contains(SoldierClips.StrafeRight);
            if (_hasStrafes)
            {
                // 2D: walk / backpedal / strafes around idle (all 1 s strides, same starting foot).
                var space = new AnimationNodeBlendSpace2D { Sync = true };
                space.AddBlendPoint(new AnimationNodeAnimation { Animation = Clip(SoldierClips.Idle) }, Vector2.Zero, -1, "idle");
                space.AddBlendPoint(new AnimationNodeAnimation { Animation = Clip(SoldierClips.Walk) }, new Vector2(0, 1), -1, "forward");
                space.AddBlendPoint(new AnimationNodeAnimation { Animation = Clip(SoldierClips.WalkBack) }, new Vector2(0, -1), -1, "back");
                space.AddBlendPoint(new AnimationNodeAnimation { Animation = Clip(SoldierClips.StrafeLeft) }, new Vector2(-1, 0), -1, "left");
                space.AddBlendPoint(new AnimationNodeAnimation { Animation = Clip(SoldierClips.StrafeRight) }, new Vector2(1, 0), -1, "right");
                dir = space;
            }
            else
            {
                // 1D along the (turned) legs' forward axis. (A 2D space with only these
                // collinear points can't triangulate and outputs nothing.)
                var line = new AnimationNodeBlendSpace1D { Sync = true, MinSpace = -1f, MaxSpace = 1f };
                line.AddBlendPoint(new AnimationNodeAnimation { Animation = Clip(SoldierClips.WalkBack) }, -1f, -1, "back");
                line.AddBlendPoint(new AnimationNodeAnimation { Animation = Clip(SoldierClips.Idle) }, 0f, -1, "idle");
                line.AddBlendPoint(new AnimationNodeAnimation { Animation = Clip(SoldierClips.Walk) }, 1f, -1, "forward");
                dir = line;
            }
            root.AddNode("dir_blend", dir);
            root.AddNode("dir_rate", new AnimationNodeTimeScale());
            root.ConnectNode("dir_rate", 0, "dir_blend");
            root.AddNode("dir_mix", new AnimationNodeBlend2());
            root.ConnectNode("dir_mix", 0, "stand_rate");
            root.ConnectNode("dir_mix", 1, "dir_rate");
        }

        var crouch = BuildLocomotion(new[] { SoldierClips.CrouchIdle, SoldierClips.CrouchWalk }, _crouchPoints);
        root.AddNode("crouch_blend", crouch);
        root.AddNode("crouch_rate", new AnimationNodeTimeScale());
        root.ConnectNode("crouch_rate", 0, "crouch_blend");

        root.AddNode("slide_anim", new AnimationNodeAnimation { Animation = Clip(_loaded.Contains(SoldierClips.Slide) ? SoldierClips.Slide : SoldierClips.CrouchIdle) });
        root.AddNode("slide_seek", new AnimationNodeTimeSeek());
        root.ConnectNode("slide_seek", 0, "slide_anim");
        root.AddNode("slide_rate", new AnimationNodeTimeScale());
        root.ConnectNode("slide_rate", 0, "slide_seek");

        // Down: collapse (one-shot) over the downed loop; rate 0 freezes a dead body.
        _hasDown = _loaded.Contains(SoldierClips.GoingDown) && _loaded.Contains(SoldierClips.Downed);
        if (_hasDown)
        {
            root.AddNode("downed_anim", new AnimationNodeAnimation { Animation = Clip(SoldierClips.Downed) });
            root.AddNode("going_down_anim", new AnimationNodeAnimation { Animation = Clip(SoldierClips.GoingDown) });
            root.AddNode("down_shot", new AnimationNodeOneShot { FadeInTime = 0.15f, FadeOutTime = 0.4f });
            root.ConnectNode("down_shot", 0, "downed_anim");
            root.ConnectNode("down_shot", 1, "going_down_anim");
            root.AddNode("down_rate", new AnimationNodeTimeScale());
            root.ConnectNode("down_rate", 0, "down_shot");
        }
        _hasTreat = _loaded.Contains(SoldierClips.Stabilise);
        if (_hasTreat)
            root.AddNode("treat_anim", new AnimationNodeAnimation { Animation = Clip(SoldierClips.Stabilise) });

        // Prone: drop down (seeked to the start each time, timed to gameplay), lie / crawl, get up.
        _hasProne = new[] { SoldierClips.GoingProne, SoldierClips.ProneIdle, SoldierClips.ExitingProne }.All(_loaded.Contains);
        if (_hasProne)
        {
            root.AddNode("prone_blend", BuildLocomotion(new[] { SoldierClips.ProneIdle, SoldierClips.ProneCrawl }, _pronePoints));
            root.AddNode("prone_rate", new AnimationNodeTimeScale());
            root.ConnectNode("prone_rate", 0, "prone_blend");
            foreach (var (node, clip) in new[] { ("going_prone", SoldierClips.GoingProne), ("exiting_prone", SoldierClips.ExitingProne) })
            {
                root.AddNode(node + "_anim", new AnimationNodeAnimation { Animation = Clip(clip) });
                root.AddNode(node + "_seek", new AnimationNodeTimeSeek());
                root.ConnectNode(node + "_seek", 0, node + "_anim");
                root.AddNode(node + "_rate", new AnimationNodeTimeScale());
                root.ConnectNode(node + "_rate", 0, node + "_seek");
            }
        }

        var stance = _stanceNode = new AnimationNodeTransition { XfadeTime = CrossFade };
        foreach (var s in Enum.GetValues<ModelStance>())
            stance.AddInput(StanceName(s));
        root.AddNode("stance", stance);
        root.ConnectNode("stance", 0, _hasDirectional ? "dir_mix" : "stand_rate");
        root.ConnectNode("stance", 1, "crouch_rate");
        root.ConnectNode("stance", 2, "slide_rate");
        root.ConnectNode("stance", 3, _hasDown ? "down_rate" : "crouch_rate");
        root.ConnectNode("stance", 4, _hasTreat ? "treat_anim" : "crouch_rate");
        root.ConnectNode("stance", 5, _hasProne ? "going_prone_rate" : "crouch_rate");
        root.ConnectNode("stance", 6, _hasProne ? "prone_rate" : "crouch_rate");
        root.ConnectNode("stance", 7, _hasProne ? "exiting_prone_rate" : "crouch_rate");
        // Hit-reaction clips: a separate layer (one-shots over an idle base) mixed over the stance
        // only while a clip plays, and only partly (the clips are theatrical). A blend-tree node can
        // feed only one input, hence the layer's own base instead of reusing "stance".
        var last = "stance";
        string? layer = null;
        foreach (var (node, clip) in ReactionClips)
        {
            if (!_loaded.Contains(clip))
                continue;
            if (layer == null)
            {
                root.AddNode("react_base", new AnimationNodeAnimation { Animation = Clip(SoldierClips.Idle) });
                layer = "react_base";
            }
            root.AddNode(node + "_anim", new AnimationNodeAnimation { Animation = Clip(clip) });
            root.AddNode(node + "_rate", new AnimationNodeTimeScale());
            root.ConnectNode(node + "_rate", 0, node + "_anim");
            root.AddNode(node + "_shot", new AnimationNodeOneShot { FadeInTime = 0.08f, FadeOutTime = 0.45f });
            root.ConnectNode(node + "_shot", 0, layer);
            root.ConnectNode(node + "_shot", 1, node + "_rate");
            _reactionNodes.Add(node);
            layer = node + "_shot";
        }
        if (layer != null && _reactionNodes.Count > 0)
        {
            root.AddNode("react_mix", new AnimationNodeBlend2());
            root.ConnectNode("react_mix", 0, "stance");
            root.ConnectNode("react_mix", 1, layer);
            last = "react_mix";
        }
        root.ConnectNode("output", 0, last);
        return root;
    }

    private AnimationNodeBlendSpace1D BuildLocomotion(string[] order, List<(float, float)> points)
    {
        var space = new AnimationNodeBlendSpace1D { Sync = false };
        points.Clear();
        foreach (var name in order)
        {
            if (!_loaded.Contains(name))
                continue;
            var info = Clips.First(c => c.Name == name);
            var position = info.BlendPosition; // idle sits at 0
            space.AddBlendPoint(new AnimationNodeAnimation { Animation = Clip(name) }, position, -1, name);
            points.Add((position, info.NativeSpeed));
        }
        if (points.Count > 0)
        {
            space.MinSpace = 0f;
            space.MaxSpace = Mathf.Max(0.01f, points.Max(p => p.Item1));
        }
        return space;
    }

    private static StringName Clip(string name) => $"{Library}/{name}";

    private static string StanceName(ModelStance s) => s.ToString().ToLowerInvariant();

    /// <summary>Lying or moving between lying and standing (procedural foot / duck layers off).</summary>
    public bool IsProne => Stance is ModelStance.GoingProne or ModelStance.Prone or ModelStance.GettingUp;
}
