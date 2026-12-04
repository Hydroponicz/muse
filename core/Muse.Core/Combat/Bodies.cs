namespace Muse.Core.Combat;

/// <summary>
/// How many dead bodies stay in the level and for how long. A player setting (performance vs.
/// immersion); the defaults are a high-end preset. Values move to the options menu later.
/// </summary>
public sealed class BodySettings
{
    /// <summary>Most bodies kept at once; the oldest is removed when a new one would go over. 0 = none kept.</summary>
    public int MaxBodies { get; set; } = 40;
    /// <summary>Seconds a body stays before it is removed. 0 = stays until the limit pushes it out.</summary>
    public float LifetimeSeconds { get; set; } = 600f;
    /// <summary>Seconds a ragdoll simulates before it is frozen in place (no physics cost afterwards).</summary>
    public float SettleSeconds { get; set; } = 4f;

    /// <summary>Preset values for the options menu.</summary>
    public static BodySettings Low() => new() { MaxBodies = 8, LifetimeSeconds = 60f, SettleSeconds = 2.5f };
    public static BodySettings Medium() => new() { MaxBodies = 20, LifetimeSeconds = 180f, SettleSeconds = 3f };
    public static BodySettings High() => new();
}

/// <summary>
/// Keeps track of dead bodies in order of death and decides which to remove: the oldest first
/// when over <see cref="BodySettings.MaxBodies"/>, and any older than the lifetime.
/// </summary>
public sealed class BodyTracker<T> where T : class
{
    private readonly List<(T Body, float DiedAt)> _bodies = new();

    public BodyTracker(BodySettings settings) => Settings = settings;

    public BodySettings Settings { get; }
    public int Count => _bodies.Count;
    public IEnumerable<T> Bodies => _bodies.Select(b => b.Body);

    /// <summary>Register a new body. Returns bodies to remove now (oldest first) to respect the limit.</summary>
    public List<T> Add(T body, float now)
    {
        Remove(body);
        _bodies.Add((body, now));
        return TrimToLimit();
    }

    /// <summary>Forget a body (revived, reset or removed elsewhere).</summary>
    public bool Remove(T body) => _bodies.RemoveAll(b => ReferenceEquals(b.Body, body)) > 0;

    /// <summary>Bodies that have outlived the lifetime or are over the (possibly lowered) limit.</summary>
    public List<T> Update(float now)
    {
        var removed = new List<T>();
        if (Settings.LifetimeSeconds > 0f)
        {
            foreach (var b in _bodies.Where(b => now - b.DiedAt >= Settings.LifetimeSeconds).ToList())
            {
                _bodies.Remove(b);
                removed.Add(b.Body);
            }
        }
        removed.AddRange(TrimToLimit());
        return removed;
    }

    private List<T> TrimToLimit()
    {
        var removed = new List<T>();
        var max = Math.Max(0, Settings.MaxBodies);
        while (_bodies.Count > max)
        {
            removed.Add(_bodies[0].Body);
            _bodies.RemoveAt(0);
        }
        return removed;
    }
}
