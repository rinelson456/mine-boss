using MineBoss.Sim;
using MineBoss.Sim.Tests.TestWorld;

namespace MineBoss.Sim.Tests;

/// <summary>ARC-03: same seed plus same commands gives the same result, checked tick by tick.</summary>
public class DeterminismTests
{
    private const int Ticks = 1000;

    private static readonly Dictionary<long, ISimCommand[]> Script = new()
    {
        [10] = new ISimCommand[] { new SetWalkerTargetCommand(0, 32, 32), new SetWalkerTargetCommand(1, 5, 60) },
        [150] = new ISimCommand[] { new SetWalkerTargetCommand(2, 63, 0), new SetWalkerTargetCommand(99, 1, 1) },
        [400] = new ISimCommand[] { new SetWalkerTargetCommand(0, 0, 0) },
        [777] = new ISimCommand[] { new SetWalkerTargetCommand(3, 40, 20), new SetWalkerTargetCommand(4, 70, 20) },
    };

    [Fact]
    public void SameSeedAndCommandsGiveIdenticalHashesEveryTick()
    {
        ulong[] first = TestWorlds.RunScripted(1849, Ticks, Script);
        ulong[] second = TestWorlds.RunScripted(1849, Ticks, Script);

        for (int tick = 0; tick < Ticks; tick++)
        {
            // Comparing every tick pins down where a divergence starts, not just that it happened.
            Assert.True(first[tick] == second[tick], $"State diverged at tick {tick}: {first[tick]:X16} vs {second[tick]:X16}");
        }
    }

    [Fact]
    public void DifferentSeedGivesDifferentState()
    {
        ulong[] a = TestWorlds.RunScripted(1849, Ticks, Script);
        ulong[] b = TestWorlds.RunScripted(1850, Ticks, Script);
        Assert.NotEqual(a[^1], b[^1]);
    }

    [Fact]
    public void DifferentCommandsGiveDifferentState()
    {
        ulong[] scripted = TestWorlds.RunScripted(1849, Ticks, Script);
        ulong[] unscripted = TestWorlds.RunScripted(1849, Ticks, new Dictionary<long, ISimCommand[]>());

        // Identical until the first command, then apart: commands really do reach the state.
        Assert.Equal(scripted[..10], unscripted[..10]);
        Assert.NotEqual(scripted[10], unscripted[10]);
    }

    [Fact]
    public void TestWorldActuallyUsesRandomness()
    {
        // Guards against a determinism test that passes only because nothing happens.
        Simulation sim = TestWorlds.Create(1849);
        var start = sim.World.System<WalkerSystem>().Position(0);
        for (int i = 0; i < Ticks; i++)
        {
            sim.Step();
        }

        Assert.NotEqual(start, sim.World.System<WalkerSystem>().Position(0));
        Assert.True(sim.World.System<GoldFindSystem>().TotalGrains > 0);
    }
}
