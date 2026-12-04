using Godot;
using Muse.Characters;
using Muse.Core.Combat;

namespace Muse.Combat;

/// <summary>
/// What a character's body does when hit or killed (shared by NPCs and the player):
/// a procedural jolt of the hit part (plus a reaction clip for NPCs on their feet), and a
/// ragdoll on death pushed by the killing hit.
/// </summary>
public static class BodyReactions
{
    /// <summary>Debug toggles / strength.</summary>
    public static bool ReactionsEnabled { get; set; } = true;
    public static float ReactionStrength { get; set; } = 1f;

    /// <summary>Call from <see cref="HealthComponent.Hit"/>. Returns the reaction played (null if none).</summary>
    public static HitReaction? OnHit(CharacterModel model, HealthComponent health, HitInfo hit, bool playClips)
    {
        var dmg = hit.Damage;
        var blast = dmg.Type == DamageType.Explosion;
        var ragdoll = model.Ragdoll;
        if (health.Model.IsDead)
        {
            // Already limp: shots and blasts push the body around while it is still simulating.
            ragdoll?.Push(hit.Point, hit.Direction, blast, Mathf.Clamp(dmg.Amount / 40f, 0.3f, 1f));
            return null;
        }
        if (!ReactionsEnabled || ReactionStrength <= 0f)
            return null;
        var reaction = HitReactionRules.For(dmg.Zone, dmg.Type, dmg.Amount);
        if (model.Reactions != null)
        {
            model.Reactions.Strength = ReactionStrength;
            model.Reactions.React(reaction, blast ? BlastDirection(model, hit) : hit.Direction);
        }
        if (playClips && health.Model.IsAlive)
        {
            var clip = reaction.Part switch
            {
                ReactionPart.LeftLeg or ReactionPart.RightLeg => "react_leg",
                ReactionPart.Torso when reaction.Strength >= 0.6f || blast => "react_stagger",
                _ => "react_flinch",
            };
            model.PlayReactionClip(clip);
        }
        return reaction;
    }

    /// <summary>Call when the character dies: goes limp, pushed by the hit that killed it (if any).</summary>
    public static void OnDied(CharacterModel model, HealthComponent health, Vector3 velocity)
    {
        if (!BodyManager.RagdollsEnabled || model.Ragdoll == null)
            return;
        model.Ragdoll.SettleSeconds = BodyManager.Settings.SettleSeconds;
        model.Reactions?.Clear();
        if (health.HitRecently() && health.LastHit is { } hit)
        {
            var blast = hit.Damage.Type == DamageType.Explosion;
            var dir = blast ? BlastDirection(model, hit) : hit.Direction;
            model.Ragdoll.Begin(velocity, hit.Point, dir, blast, Mathf.Clamp(hit.Damage.Amount / 40f, 0.4f, 1f));
        }
        else
            model.Ragdoll.Begin(velocity, Vector3.Zero, Vector3.Zero);
    }

    /// <summary>Explosions carry the blast centre as the point: push away from it.</summary>
    private static Vector3 BlastDirection(Node3D model, HitInfo hit)
    {
        var away = model.GlobalPosition + Vector3.Up - hit.Point;
        return away.LengthSquared() > 1e-4f ? away.Normalized() : hit.Direction;
    }
}
