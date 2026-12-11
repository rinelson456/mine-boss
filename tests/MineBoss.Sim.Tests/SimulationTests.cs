using MineBoss.Sim;
using MineBoss.Sim.Tests.TestWorld;

namespace MineBoss.Sim.Tests;

public class SimulationTests
{
    [Fact]
    public void StepAdvancesTickByOne()
    {
        var sim = new Simulation(1, TestContent.Real);
        Assert.Equal(0, sim.Tick);
        sim.Step();
        sim.Step();
        Assert.Equal(2, sim.Tick);
    }

    [Fact]
    public void SystemsRunInTheOrderAdded()
    {
        var events = new List<string>();
        var sim = new Simulation(1, TestContent.Real);
        sim.AddSystem(new ProbeSystem("terrain", events));
        sim.AddSystem(new ProbeSystem("water", events));
        sim.Step();
        sim.Step();
        Assert.Equal(new[] { "terrain@0 value=0", "water@0 value=0", "terrain@1 value=0", "water@1 value=0" }, events);
    }

    [Fact]
    public void SystemsCannotBeAddedAfterTheFirstTick()
    {
        var sim = new Simulation(1, TestContent.Real);
        sim.Step();
        Assert.Throws<InvalidOperationException>(() => sim.AddSystem(new ProbeSystem("late", new List<string>())));
    }

    [Fact]
    public void SystemNamesMustBeUnique()
    {
        var sim = new Simulation(1, TestContent.Real);
        sim.AddSystem(new ProbeSystem("water", new List<string>()));
        Assert.Throws<ArgumentException>(() => sim.AddSystem(new ProbeSystem("water", new List<string>())));
    }

    [Fact]
    public void StepIsNotReentrant()
    {
        var sim = new Simulation(1, TestContent.Real);
        var probe = new ProbeSystem("probe", new List<string>());
        probe.OnStep = _ => sim.Step();
        sim.AddSystem(probe);
        Assert.Throws<InvalidOperationException>(() => sim.Step());
    }

    [Fact]
    public void LookupFindsSystemByType()
    {
        Simulation sim = TestWorlds.Create(1);
        Assert.Equal("Walkers", sim.World.System<WalkerSystem>().Name);
        Assert.Throws<InvalidOperationException>(() => sim.World.System<ProbeSystem>());
    }

    [Fact]
    public void ClockDrivenRunMatchesDirectSteps()
    {
        // Frame timing decides when ticks happen, never what they do: uneven frames
        // that add up to the same number of ticks must reach the same state.
        Simulation direct = TestWorlds.Create(1849);
        for (int i = 0; i < 50; i++)
        {
            direct.Step();
        }

        Simulation framed = TestWorlds.Create(1849);
        var clock = new TickClock();
        double[] frames = { 0.016, 0.033, 0.25, 0.001, 0.4, 0.016 };
        int frame = 0;
        while (framed.Tick < 50)
        {
            int ticks = clock.Advance(frames[frame++ % frames.Length]);
            for (int i = 0; i < ticks && framed.Tick < 50; i++)
            {
                framed.Step();
            }
        }

        Assert.Equal(direct.StateHash(), framed.StateHash());
    }
}
