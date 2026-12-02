using Muse.Core.Debug;
using Xunit;

namespace Muse.Core.Tests;

public class DebugRegistryTests
{
    [Fact]
    public void IdIsSluggedFromCategoryAndLabel() =>
        Assert.Equal("input.rumble_strength", DebugCommand.MakeId("Input", "Rumble strength"));

    [Fact]
    public void ActionRuns()
    {
        var registry = new DebugRegistry();
        var ran = 0;
        registry.Register(DebugCommand.Action("World", "Spawn enemy", () => ran++));
        registry.Execute("world.spawn_enemy");
        Assert.Equal(1, ran);
    }

    [Fact]
    public void ToggleFlipsOrSets()
    {
        var registry = new DebugRegistry();
        var god = false;
        registry.Register(DebugCommand.Toggle("Player", "God mode", () => god, v => god = v));
        registry.Execute("player.god_mode");
        Assert.True(god);
        registry.Execute("player.god_mode off");
        Assert.False(god);
        Assert.Contains("expected on/off", registry.Execute("player.god_mode maybe"));
    }

    [Fact]
    public void SliderClampsToRange()
    {
        var registry = new DebugRegistry();
        var scale = 1f;
        registry.Register(DebugCommand.Slider("Game", "Time scale", () => scale, v => scale = v, 0.1f, 2f, 0.1f));
        registry.Execute("game.time_scale 5");
        Assert.Equal(2f, scale);
        registry.Execute("game.time_scale 0.5");
        Assert.Equal(0.5f, scale);
    }

    [Fact]
    public void UnknownCommandSuggestsMatches()
    {
        var registry = new DebugRegistry();
        registry.Register(DebugCommand.Action("Input", "Test rumble", () => { }));
        Assert.Contains("input.test_rumble", registry.Execute("rumble"));
    }

    [Fact]
    public void DisposingHandleUnregisters()
    {
        var registry = new DebugRegistry();
        var handle = registry.Register(DebugCommand.Action("A", "B", () => { }));
        Assert.Single(registry.Commands);
        handle.Dispose();
        Assert.Empty(registry.Commands);
    }

    [Fact]
    public void ReRegisteringReplaces()
    {
        var registry = new DebugRegistry();
        registry.Register(DebugCommand.Action("A", "B", () => { }));
        registry.Register(DebugCommand.Action("A", "B", () => { }));
        Assert.Single(registry.Commands);
    }

    [Fact]
    public void HelpListsCommands()
    {
        var registry = new DebugRegistry();
        registry.Register(DebugCommand.Toggle("Input", "Rumble", () => true, _ => { }, "Gamepad vibration"));
        Assert.Contains("input.rumble [on|off]", registry.Execute("help"));
    }
}
