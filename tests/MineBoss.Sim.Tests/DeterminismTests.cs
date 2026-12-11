using MineBoss.Sim;
using MineBoss.Sim.Tests.TestWorld;

namespace MineBoss.Sim.Tests;

/// <summary>ARC-03: same seed, content and commands give the same result, checked tick by tick.</summary>
public class DeterminismTests
{
    private const int Ticks = 1000;

    private static EntityId Walker(int id) => new(id);

    // Covers commands that change components, create entities (#13, #14) and destroy them,
    // plus rejected commands, so the entity model is exercised end to end.
    private static readonly Dictionary<long, ISimCommand[]> Script = new()
    {
        [10] = new ISimCommand[] { new SetWalkerTargetCommand(Walker(1), 32, 32), new SetWalkerTargetCommand(Walker(2), 5, 60) },
        [150] = new ISimCommand[] { new SetWalkerTargetCommand(Walker(3), 63, 0), new SetWalkerTargetCommand(Walker(99), 1, 1) },
        [200] = new ISimCommand[] { new HireWalkerCommand(30, 30), new HireWalkerCommand(70, 0) },
        [250] = new ISimCommand[] { new SetWalkerTargetCommand(Walker(13), 0, 63), new HireWalkerCommand(1, 1) },
        [300] = new ISimCommand[] { new DismissWalkerCommand(Walker(3)), new DismissWalkerCommand(Walker(50)) },
        [400] = new ISimCommand[] { new SetWalkerTargetCommand(Walker(1), 0, 0), new SetWalkerTargetCommand(Walker(3), 1, 1) },
        [777] = new ISimCommand[] { new DismissWalkerCommand(Walker(13)), new SetWalkerTargetCommand(Walker(14), 40, 20) },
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
    public void ScriptCreatesAndDestroysEntitiesAsExpected()
    {
        Simulation sim = TestWorlds.Create(1849);
        TestWorlds.RunScripted(sim, Ticks, Script);

        // 12 initial + #13 and #14 hired - #3 and #13 dismissed = 12. Rejected: target #99,
        // the off-map hire at (70, 0), dismiss #50 and re-targeting the dismissed #3.
        Assert.Equal(12, sim.World.Entities.Count);
        Assert.False(sim.World.Entities.Exists(Walker(3)));
        Assert.False(sim.World.Entities.Exists(Walker(13)));
        Assert.True(sim.World.Entities.Exists(Walker(14)));
        Assert.False(sim.World.Entities.Exists(Walker(15)));
        Assert.Equal(4, sim.CommandLog.Count(r => !r.Result.Applied));
        Assert.Equal(sim.World.Entities.All(), sim.World.Entities.Store<Position>().Ids());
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
    public void DifferentSimContentGivesDifferentHashFromTheStart()
    {
        GameContent denserBedrock = ContentLoader.Load(TestContent.MaterialsWith(root =>
            TestContent.Material(root, 4)["densityKgPerM3"] = 2700));

        ulong[] real = TestWorlds.RunScripted(TestWorlds.Create(1849), 1, Script);
        ulong[] edited = TestWorlds.RunScripted(TestWorlds.Create(1849, denserBedrock), 1, Script);
        Assert.NotEqual(real[0], edited[0]);
    }

    [Fact]
    public void ViewOnlyContentChangeKeepsHashes()
    {
        // A colour or name tweak must not invalidate replays.
        GameContent recoloured = ContentLoader.Load(TestContent.MaterialsWith(root =>
        {
            TestContent.Material(root, 0)["colour"] = "#112233";
            TestContent.Material(root, 0)["displayName"] = "Black loam";
        }));

        ulong[] real = TestWorlds.RunScripted(TestWorlds.Create(1849), Ticks, Script);
        ulong[] edited = TestWorlds.RunScripted(TestWorlds.Create(1849, recoloured), Ticks, Script);
        Assert.Equal(real, edited);
    }

    [Fact]
    public void TestWorldActuallyUsesRandomness()
    {
        // Guards against a determinism test that passes only because nothing happens.
        Simulation sim = TestWorlds.Create(1849);
        Position start = sim.World.Entities.Get<Position>(Walker(1));
        for (int i = 0; i < Ticks; i++)
        {
            sim.Step();
        }

        Position end = sim.World.Entities.Get<Position>(Walker(1));
        Assert.NotEqual((start.X, start.Z), (end.X, end.Z));
        Assert.True(GoldFindSystem.TotalGrains(sim.World) > 0);
    }
}
