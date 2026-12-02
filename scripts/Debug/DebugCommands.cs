using Muse.Core.Debug;

namespace Muse.Debug;

/// <summary>
/// Global debug command registry. Features register here in _Ready and
/// dispose the returned handle in _ExitTree, e.g.
/// <code>_debug.Add(DebugCommands.Registry.Register(DebugCommand.Toggle(...)));</code>
/// </summary>
public static class DebugCommands
{
    public static DebugRegistry Registry { get; } = new();
}
