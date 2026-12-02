namespace Muse.Core;

/// <summary>
/// Deterministic random source. Every procedurally generated thing (missions,
/// ambushes, recruits) should draw from a seeded instance so a run can be
/// reproduced exactly from its seed — essential for debugging and for
/// shareable "daily contract" style runs.
/// </summary>
public sealed class SeededRandom
{
    private readonly Random _rng;

    public SeededRandom(int seed)
    {
        Seed = seed;
        _rng = new Random(seed);
    }

    public int Seed { get; }

    /// <summary>Returns an int in [minInclusive, maxExclusive).</summary>
    public int Range(int minInclusive, int maxExclusive) => _rng.Next(minInclusive, maxExclusive);

    /// <summary>Returns a float in [0, 1).</summary>
    public float NextFloat() => (float)_rng.NextDouble();

    /// <summary>Returns true with the given probability (0..1).</summary>
    public bool Chance(float probability) => NextFloat() < probability;

    /// <summary>Derives an independent child stream, e.g. one per mission.</summary>
    public SeededRandom Fork() => new(_rng.Next());
}
