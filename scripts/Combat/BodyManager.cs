using Godot;
using Muse.Core.Combat;

namespace Muse.Combat;

/// <summary>A dead body the <see cref="BodyManager"/> can clear away.</summary>
public interface IDeadBody
{
    /// <summary>Take the body out of the level (dummies hide until reset; enemies are deleted).</summary>
    void RemoveBody();
}

/// <summary>
/// Keeps the number of dead bodies in the level within the player's settings (count and
/// lifetime, see <see cref="BodySettings"/>), removing the oldest first. One per game,
/// created on first use. The player's own body is never removed.
/// </summary>
public partial class BodyManager : Node
{
    private static BodyManager? _instance;

    /// <summary>Shared settings (an options-menu setting later; defaults are the high-end preset).</summary>
    public static BodySettings Settings { get; } = BodySettings.High();
    /// <summary>Ragdolls on/off (off: bodies keep the downed animation pose).</summary>
    public static bool RagdollsEnabled { get; set; } = true;

    private readonly BodyTracker<IDeadBody> _tracker = new(Settings);
    private double _checkTimer;

    public static BodyManager Instance
    {
        get
        {
            if (_instance == null || !IsInstanceValid(_instance))
            {
                _instance = new BodyManager { Name = "BodyManager" };
                var root = ((SceneTree)Engine.GetMainLoop()).Root;
                root.CallDeferred(Node.MethodName.AddChild, _instance);
            }
            return _instance;
        }
    }

    public int Count => _tracker.Count;
    private static float Now => Time.GetTicksMsec() / 1000f;

    public void Register(IDeadBody body)
    {
        foreach (var old in _tracker.Add(body, Now))
            old.RemoveBody();
    }

    public void Unregister(IDeadBody body) => _tracker.Remove(body);

    /// <summary>Apply changed settings now (e.g. the limit was lowered in the menu).</summary>
    public void Enforce()
    {
        foreach (var old in _tracker.Update(Now))
            old.RemoveBody();
    }

    public void RemoveAll()
    {
        foreach (var b in new System.Collections.Generic.List<IDeadBody>(_tracker.Bodies))
        {
            _tracker.Remove(b);
            b.RemoveBody();
        }
    }

    public override void _Process(double delta)
    {
        _checkTimer -= delta;
        if (_checkTimer > 0)
            return;
        _checkTimer = 1.0; // lifetimes are minutes long: once a second is plenty
        Enforce();
    }
}
