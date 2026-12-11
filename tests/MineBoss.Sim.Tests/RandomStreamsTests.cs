using MineBoss.Sim;

namespace MineBoss.Sim.Tests;

public class RandomStreamsTests
{
    [Fact]
    public void SameNameReturnsSameInstance()
    {
        var streams = new RandomStreams(1849);
        Assert.Same(streams.Get("water"), streams.Get("water"));
    }

    [Fact]
    public void SameSeedAndNameGiveSameSequence()
    {
        SimRandom a = new RandomStreams(1849).Get("deposition");
        SimRandom b = new RandomStreams(1849).Get("deposition");
        for (int i = 0; i < 100; i++)
        {
            Assert.Equal(a.NextUInt(), b.NextUInt());
        }
    }

    [Fact]
    public void DifferentNamesGiveDifferentSequences()
    {
        var streams = new RandomStreams(1849);
        Assert.NotEqual(First(streams.Get("weather"), 8), First(streams.Get("deposition"), 8));
    }

    [Fact]
    public void NeighbouringSeedsGiveDifferentSequences()
    {
        Assert.NotEqual(First(new RandomStreams(1849).Get("weather"), 8), First(new RandomStreams(1850).Get("weather"), 8));
    }

    [Fact]
    public void DrawingFromOneStreamDoesNotShiftAnother()
    {
        // The point of per-system streams: extra draws in one system leave the others alone.
        var quiet = new RandomStreams(1849);
        uint[] baseline = First(quiet.Get("deposition"), 20);

        var busy = new RandomStreams(1849);
        SimRandom weather = busy.Get("weather");
        for (int i = 0; i < 1000; i++)
        {
            weather.NextUInt();
        }

        Assert.Equal(baseline, First(busy.Get("deposition"), 20));
    }

    [Fact]
    public void CreationOrderDoesNotMatter()
    {
        var first = new RandomStreams(1849);
        first.Get("a");
        uint[] fromFirst = First(first.Get("b"), 10);

        var second = new RandomStreams(1849);
        uint[] fromSecond = First(second.Get("b"), 10);
        second.Get("a");

        Assert.Equal(fromFirst, fromSecond);
    }

    [Fact]
    public void StreamDerivationIsPinned()
    {
        // Golden values: if this fails, the seed-to-stream derivation changed, which would change
        // every existing seeded map. Only update these on purpose (and bump the save version, ARC-07).
        SimRandom stream = new RandomStreams(1849).Get("deposition");
        Assert.Equal(new uint[] { GoldenA, GoldenB, GoldenC }, First(stream, 3));
    }

    [Fact]
    public void EmptyNameThrows()
    {
        Assert.Throws<ArgumentException>(() => new RandomStreams(1).Get(""));
    }

    private const uint GoldenA = 318253737;
    private const uint GoldenB = 4208797273;
    private const uint GoldenC = 3286634036;

    private static uint[] First(SimRandom random, int count)
    {
        var values = new uint[count];
        for (int i = 0; i < count; i++)
        {
            values[i] = random.NextUInt();
        }

        return values;
    }
}
