using System.Globalization;

namespace Muse.Core.Debug;

/// <summary>
/// All registered debug commands. Every feature registers its own commands
/// (see the definition of done in docs/WORKFLOW.md). Registration returns a
/// handle; dispose it when the owning object goes away.
/// </summary>
public sealed class DebugRegistry
{
    private readonly List<DebugCommand> _commands = new();

    public event Action? Changed;

    public IReadOnlyList<DebugCommand> Commands => _commands;

    public IEnumerable<string> Categories => _commands.Select(c => c.Category).Distinct();

    public IDisposable Register(DebugCommand command)
    {
        // Re-registering (e.g. a scene reloaded) replaces the old command.
        _commands.RemoveAll(c => c.Id == command.Id);
        _commands.Add(command);
        Changed?.Invoke();
        return new Handle(this, command);
    }

    public bool Unregister(DebugCommand command)
    {
        var removed = _commands.Remove(command);
        if (removed)
            Changed?.Invoke();
        return removed;
    }

    public DebugCommand? Find(string id) =>
        _commands.FirstOrDefault(c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Runs a console line and returns the text to print.
    ///   help                     list commands
    ///   &lt;action&gt;                 run it
    ///   &lt;toggle&gt; [on|off]        flip, or set
    ///   &lt;slider&gt; [value]         show, or set (clamped to range)
    /// </summary>
    public string Execute(string line)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return "";
        if (parts[0] is "help" or "?")
            return HelpText(parts.Length > 1 ? parts[1] : null);

        var command = Find(parts[0]);
        if (command == null)
        {
            var suggestions = _commands.Where(c => c.Id.Contains(parts[0], StringComparison.OrdinalIgnoreCase)).Select(c => c.Id).Take(5).ToList();
            return suggestions.Count > 0
                ? $"Unknown command '{parts[0]}'. Did you mean: {string.Join(", ", suggestions)}"
                : $"Unknown command '{parts[0]}'. Type 'help'.";
        }

        var arg = parts.Length > 1 ? parts[1] : null;
        switch (command.Kind)
        {
            case DebugCommandKind.Action:
                command.Run!();
                return $"{command.Id}: done";
            case DebugCommandKind.Toggle:
                bool value;
                if (arg == null)
                    value = !command.GetBool!();
                else if (!TryParseBool(arg, out value))
                    return $"{command.Id}: expected on/off, got '{arg}'";
                command.SetBool!(value);
                return $"{command.Id} = {command.ValueText}";
            case DebugCommandKind.Slider:
                if (arg == null)
                    return $"{command.Id} = {command.ValueText} (range {command.Min}..{command.Max})";
                if (!float.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                    return $"{command.Id}: expected a number, got '{arg}'";
                command.SetFloat!(Math.Clamp(number, command.Min, command.Max));
                return $"{command.Id} = {command.ValueText}";
            default:
                return "";
        }
    }

    private string HelpText(string? filter)
    {
        var lines = _commands
            .Where(c => filter == null || c.Id.StartsWith(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.Id)
            .Select(c => $"{c.Id}{KindHint(c)}{(c.Help.Length > 0 ? "  — " + c.Help : "")}");
        return string.Join("\n", lines.DefaultIfEmpty("No commands."));
    }

    private static string KindHint(DebugCommand c) => c.Kind switch
    {
        DebugCommandKind.Toggle => " [on|off]",
        DebugCommandKind.Slider => $" [{c.Min}..{c.Max}]",
        _ => "",
    };

    private static bool TryParseBool(string text, out bool value)
    {
        switch (text.ToLowerInvariant())
        {
            case "on" or "true" or "1" or "yes": value = true; return true;
            case "off" or "false" or "0" or "no": value = false; return true;
            default: value = false; return false;
        }
    }

    private sealed class Handle(DebugRegistry registry, DebugCommand command) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            registry.Unregister(command);
        }
    }
}
