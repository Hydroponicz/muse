namespace Muse.Core.Combat;

/// <summary>Body part that visibly reacts to a hit.</summary>
public enum ReactionPart { Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg }

/// <param name="Strength">0..1: how hard the part jolts (scales the animation and impulses).</param>
/// <param name="StumbleSeconds">Legs: time moving slowly (can't sprint) after the hit. 0 = none.</param>
/// <param name="AimKickDegrees">Player: how far the aim is thrown off.</param>
/// <param name="CameraShake">Player: camera shake amount 0..1.</param>
public sealed record HitReaction(ReactionPart Part, float Strength, float StumbleSeconds, float AimKickDegrees, float CameraShake);

/// <summary>
/// What a hit does to the body (the same for every character; the player also gets the aim
/// kick and camera shake): arms flinch, torso hits jolt the upper body back, head hits snap the
/// head, leg hits buckle the leg and make the character stumble. Explosions jolt the whole body.
/// </summary>
public static class HitReactionRules
{
    /// <summary>Damage that gives a full-strength reaction.</summary>
    public const float FullStrengthDamage = 40f;

    public static HitReaction For(HitZone zone, DamageType type, float amount)
    {
        var strength = Math.Clamp(amount / FullStrengthDamage, 0.25f, 1f);
        if (type == DamageType.Explosion)
        {
            strength = Math.Clamp(amount / 50f, 0.2f, 1f);
            return new HitReaction(ReactionPart.Torso, strength, 1.0f * strength, 6f * strength, strength);
        }
        return zone switch
        {
            HitZone.Head => new HitReaction(ReactionPart.Head, strength, 0f, 6f * strength, 0.6f * strength),
            HitZone.Heart or HitZone.Chest or HitZone.Abdomen => new HitReaction(ReactionPart.Torso, strength, 0f, 2.5f * strength, 0.4f * strength),
            HitZone.LeftArm => new HitReaction(ReactionPart.LeftArm, strength, 0f, 3f * strength, 0.25f * strength),
            HitZone.RightArm => new HitReaction(ReactionPart.RightArm, strength, 0f, 4.5f * strength, 0.25f * strength),
            HitZone.LeftLeg => new HitReaction(ReactionPart.LeftLeg, strength, 0.7f * strength, 1.5f * strength, 0.3f * strength),
            _ => new HitReaction(ReactionPart.RightLeg, strength, 0.7f * strength, 1.5f * strength, 0.3f * strength),
        };
    }
}
