using MineBoss.Sim;

namespace MineBoss.Sim.Tests;

public class SimRandomTests
{
    [Fact]
    public void MatchesPcg32ReferenceOutput()
    {
        // First outputs of the reference pcg32-demo (pcg-c-basic) seeded with (42, 54).
        // If this fails, the generator changed and every seeded game would play out differently.
        var random = new SimRandom(42, 54);
        uint[] expected = { 0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e };
        foreach (uint value in expected)
        {
            Assert.Equal(value, random.NextUInt());
        }
    }

    [Fact]
    public void SameSeedGivesSameSequence()
    {
        var a = new SimRandom(1849, 7);
        var b = new SimRandom(1849, 7);
        for (int i = 0; i < 1000; i++)
        {
            Assert.Equal(a.NextInt(-500, 500), b.NextInt(-500, 500));
        }
    }

    [Fact]
    public void DifferentSeedsDiverge()
    {
        var a = new SimRandom(1849, 7);
        var b = new SimRandom(1850, 7);
        int same = 0;
        for (int i = 0; i < 100; i++)
        {
            if (a.NextUInt() == b.NextUInt())
            {
                same++;
            }
        }

        Assert.True(same < 3);
    }

    [Fact]
    public void RestoredStateContinuesTheSameSequence()
    {
        var original = new SimRandom(1849, 7);
        for (int i = 0; i < 37; i++)
        {
            original.NextUInt();
        }

        SimRandom restored = SimRandom.FromState(original.State);
        for (int i = 0; i < 100; i++)
        {
            Assert.Equal(original.NextUInt(), restored.NextUInt());
        }
    }

    [Fact]
    public void FromStateRejectsEvenIncrement()
    {
        Assert.Throws<ArgumentException>(() => SimRandom.FromState(new RandomState(1, 2)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(1000)]
    [InlineData(int.MaxValue)]
    public void NextIntStaysInRange(int max)
    {
        var random = new SimRandom(3, 5);
        for (int i = 0; i < 5000; i++)
        {
            int value = random.NextInt(max);
            Assert.InRange(value, 0, max - 1);
        }
    }

    [Fact]
    public void NextIntRangeCoversNegativesAndHitsBothEnds()
    {
        var random = new SimRandom(11, 13);
        var seen = new HashSet<int>();
        for (int i = 0; i < 2000; i++)
        {
            int value = random.NextInt(-1, 2);
            Assert.InRange(value, -1, 1);
            seen.Add(value);
        }

        Assert.Equal(new[] { -1, 0, 1 }, seen.OrderBy(v => v));
    }

    [Fact]
    public void NextIntFullIntRangeDoesNotOverflow()
    {
        var random = new SimRandom(17, 19);
        for (int i = 0; i < 1000; i++)
        {
            int value = random.NextInt(int.MinValue, int.MaxValue);
            Assert.NotEqual(int.MaxValue, value);
        }
    }

    [Fact]
    public void NextIntIsRoughlyUniform()
    {
        // 60,000 draws over 6 buckets: each should be near 10,000. A wide margin keeps
        // this from being flaky while still catching gross bias (e.g. a broken bound).
        var random = new SimRandom(23, 29);
        var counts = new int[6];
        for (int i = 0; i < 60_000; i++)
        {
            counts[random.NextInt(6)]++;
        }

        Assert.All(counts, count => Assert.InRange(count, 9_500, 10_500));
    }

    [Fact]
    public void ChanceExtremesAreCertain()
    {
        var random = new SimRandom(31, 37);
        for (int i = 0; i < 1000; i++)
        {
            Assert.False(random.Chance(0, 10));
            Assert.True(random.Chance(10, 10));
        }
    }

    [Fact]
    public void InvalidArgumentsThrow()
    {
        var random = new SimRandom(1, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => random.NextInt(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => random.NextInt(5, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => random.NextUInt(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => random.Chance(3, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => random.Chance(1, 0));
    }
}
