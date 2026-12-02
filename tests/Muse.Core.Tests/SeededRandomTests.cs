using Muse.Core;
using Xunit;

namespace Muse.Core.Tests;

public class SeededRandomTests
{
    [Fact]
    public void SameSeed_ProducesSameSequence()
    {
        var a = new SeededRandom(1234);
        var b = new SeededRandom(1234);
        for (var i = 0; i < 100; i++)
            Assert.Equal(a.Range(0, 1000), b.Range(0, 1000));
    }

    [Fact]
    public void Fork_IsDeterministic()
    {
        var a = new SeededRandom(42).Fork();
        var b = new SeededRandom(42).Fork();
        Assert.Equal(a.Seed, b.Seed);
    }

    [Fact]
    public void Range_StaysInBounds()
    {
        var rng = new SeededRandom(7);
        for (var i = 0; i < 1000; i++)
        {
            var v = rng.Range(-5, 5);
            Assert.InRange(v, -5, 4);
        }
    }
}
