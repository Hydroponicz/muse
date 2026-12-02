using Godot;
using Muse.Core;

namespace Muse;

/// <summary>Boot scene. Placeholder until the main menu exists.</summary>
public partial class Main : Node3D
{
    public override void _Ready()
    {
        var rng = new SeededRandom((int)Time.GetUnixTimeFromSystem());
        GD.Print($"Muse booted. Run seed: {rng.Seed}");
    }
}
