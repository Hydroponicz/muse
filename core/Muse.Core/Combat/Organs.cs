namespace Muse.Core.Combat;

/// <summary>Organs and vessels inside the body. A shot's path through them decides its effect.</summary>
public enum Organ
{
    Brain, UpperSpine, Heart, LungLeft, LungRight, Liver, Kidney,
    NeckArtery, FemoralLeft, FemoralRight, LowerSpine,
}

/// <param name="Instant">Kills instantly.</param>
/// <param name="BleedPerSecond">Health lost per second until stabilised.</param>
/// <param name="Collapse">Can't stay standing: goes down at once (not dead).</param>
public sealed record OrganEffect(bool Instant = false, float BleedPerSecond = 0f, bool Collapse = false);

public static class Anatomy
{
    /// <summary>Default effects (tunable). Bleed rates are health/second from 100 health.</summary>
    public static OrganEffect Effect(Organ organ) => organ switch
    {
        Organ.Brain or Organ.UpperSpine or Organ.Heart => new(Instant: true),
        Organ.NeckArtery => new(BleedPerSecond: 12f),
        Organ.FemoralLeft or Organ.FemoralRight => new(BleedPerSecond: 8f),
        Organ.Liver => new(BleedPerSecond: 5f),
        Organ.LungLeft or Organ.LungRight => new(BleedPerSecond: 3.5f),
        Organ.Kidney => new(BleedPerSecond: 3f),
        Organ.LowerSpine => new(Collapse: true, BleedPerSecond: 1f),
        _ => new(),
    };

    /// <summary>Slow bleed from a wound that hit no organ (muscle, bone).</summary>
    public const float FleshBleedPerSecond = 0.4f;

    public static string Name(Organ o) => o switch
    {
        Organ.UpperSpine => "upper spine",
        Organ.LowerSpine => "lower spine",
        Organ.LungLeft => "left lung",
        Organ.LungRight => "right lung",
        Organ.NeckArtery => "neck artery",
        Organ.FemoralLeft => "left femoral artery",
        Organ.FemoralRight => "right femoral artery",
        _ => o.ToString().ToLowerInvariant(),
    };
}
