using MineBoss.Sim;

namespace MineBoss.Sim.Tests;

public class TickClockTests
{
    [Fact]
    public void AccumulatesPartialFramesIntoWholeTicks()
    {
        var clock = new TickClock(ticksPerSecond: 10);
        Assert.Equal(2, clock.Advance(0.25));
        Assert.Equal(0.5, clock.Alpha, 6);
        Assert.Equal(1, clock.Advance(0.05));
        Assert.Equal(0.0, clock.Alpha, 6);
    }

    [Fact]
    public void SixtyFpsFramesGiveExactlyTenTicksPerSecond()
    {
        var clock = new TickClock(ticksPerSecond: 10, maxTicksPerAdvance: 8);
        int total = 0;
        for (int frame = 0; frame < 600; frame++)
        {
            total += clock.Advance(1.0 / 60.0);
        }

        // 600 frames of 16,667 us rounds to 10.0002 s: 100 ticks, no drift.
        Assert.Equal(100, total);
    }

    [Fact]
    public void SpeedMultipliesTicks()
    {
        var clock = new TickClock(ticksPerSecond: 10) { Speed = 4 };
        Assert.Equal(4, clock.Advance(0.1));
    }

    [Fact]
    public void PausedClockRunsNoTicksAndKeepsProgress()
    {
        var clock = new TickClock(ticksPerSecond: 10);
        clock.Advance(0.05);
        clock.Speed = 0;
        Assert.Equal(0, clock.Advance(10));
        clock.Speed = 1;
        Assert.Equal(1, clock.Advance(0.05));
    }

    [Fact]
    public void LongStallIsCappedAndCounted()
    {
        var clock = new TickClock(ticksPerSecond: 10, maxTicksPerAdvance: 8);
        Assert.Equal(8, clock.Advance(5.0));
        Assert.Equal(42, clock.DroppedTicks);
        Assert.Equal(1, clock.Advance(0.1));
    }

    [Fact]
    public void InvalidInputsThrow()
    {
        var clock = new TickClock();
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(-0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Speed = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Speed = TickClock.MaxSpeed + 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => new TickClock(ticksPerSecond: 7));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TickClock(maxTicksPerAdvance: 0));
    }
}
