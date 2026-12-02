namespace Muse.Core.Debug;

public enum DebugCommandKind
{
    /// <summary>Runs something once (e.g. "Spawn enemy").</summary>
    Action,
    /// <summary>On/off value (e.g. "God mode").</summary>
    Toggle,
    /// <summary>Number in a range (e.g. "Time scale").</summary>
    Slider,
}

/// <summary>
/// A debug command, engine-independent. Shown in the controller-friendly
/// debug menu and callable from the keyboard console by its <see cref="Id"/>.
/// </summary>
public sealed class DebugCommand
{
    private DebugCommand(string category, string label, DebugCommandKind kind)
    {
        Category = category;
        Label = label;
        Kind = kind;
        Id = MakeId(category, label);
    }

    public string Category { get; }
    public string Label { get; }
    public DebugCommandKind Kind { get; }

    /// <summary>Console name, e.g. "input.rumble_strength".</summary>
    public string Id { get; }

    public string Help { get; init; } = "";

    public Action? Run { get; private init; }
    public Func<bool>? GetBool { get; private init; }
    public Action<bool>? SetBool { get; private init; }
    public Func<float>? GetFloat { get; private init; }
    public Action<float>? SetFloat { get; private init; }
    public float Min { get; private init; }
    public float Max { get; private init; }
    public float Step { get; private init; }

    public static DebugCommand Action(string category, string label, Action run, string help = "") =>
        new(category, label, DebugCommandKind.Action) { Run = run, Help = help };

    public static DebugCommand Toggle(string category, string label, Func<bool> get, Action<bool> set, string help = "") =>
        new(category, label, DebugCommandKind.Toggle) { GetBool = get, SetBool = set, Help = help };

    public static DebugCommand Slider(string category, string label, Func<float> get, Action<float> set,
        float min, float max, float step, string help = "")
    {
        if (max <= min)
            throw new ArgumentException("max must be greater than min");
        return new(category, label, DebugCommandKind.Slider)
        {
            GetFloat = get, SetFloat = set, Min = min, Max = max, Step = step, Help = help,
        };
    }

    /// <summary>Current value as text, for the console and menu.</summary>
    public string ValueText => Kind switch
    {
        DebugCommandKind.Toggle => GetBool!() ? "on" : "off",
        DebugCommandKind.Slider => GetFloat!().ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
        _ => "",
    };

    public static string MakeId(string category, string label) => $"{Slug(category)}.{Slug(label)}";

    private static string Slug(string text)
    {
        var chars = text.Trim().ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray();
        var slug = new string(chars);
        while (slug.Contains("__"))
            slug = slug.Replace("__", "_");
        return slug.Trim('_');
    }
}
