using MineBoss.Sim;
using MineBoss.Sim.Tests.TestWorld;
using Xunit.Abstractions;

namespace MineBoss.Sim.Tests;

public class WaterTests
{
    private const int WetMm = 5;
    private readonly ITestOutputHelper _output;

    public WaterTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void WarmUpLeavesTheCreekFlowingToTheDrain()
    {
        MineWorld world = MineWorlds.Flowing();
        _output.WriteLine($"Generation {world.GenerationTime.TotalMilliseconds:F0} ms, water warm-up {world.WarmUpTime.TotalMilliseconds:F0} ms");

        IReadOnlyTerrain terrain = world.Terrain;
        Assert.True(world.Water.DrainedMm > 0, "Creek water should already reach the drain edge");
        int last = terrain.Width - 1;
        Assert.True(world.Water.DepthMm(last, terrain.CreekCenterZ(last)) > WetMm);
        Assert.True(world.Water.DepthMm(0, terrain.CreekCenterZ(0)) > WetMm);

        // Warm-up is part of the world: added and on-map water already account for it.
        Assert.Equal(world.Water.AddedMm - world.Water.DrainedMm, world.Water.TotalMm);
    }

    [Fact]
    public void WaterIsConservedEveryTickApartFromSourceAndDrain()
    {
        MineWorld world = MineWorlds.Flowing();
        world.Sim.Enqueue(new DigCommand(40, world.Terrain.CreekCenterZ(40) + 4, 2, 300, world.DebugDigger));
        for (int tick = 0; tick < 200; tick++)
        {
            world.Step(1);
            Assert.Equal(world.Water.AddedMm - world.Water.DrainedMm, world.Water.TotalMm);
        }
    }

    [Fact]
    public void NoDepthEverGoesNegative()
    {
        MineWorld world = MineWorlds.Flowing();
        world.Sim.Enqueue(new DigCommand(40, world.Terrain.CreekCenterZ(40), 3, 400, world.DebugDigger));
        world.Step(100);
        for (int z = 0; z < world.Terrain.Depth; z++)
        {
            for (int x = 0; x < world.Terrain.Width; x++)
            {
                Assert.True(world.Water.DepthMm(x, z) >= 0);
            }
        }
    }

    [Fact]
    public void WaterFlowsIntoADugTrench()
    {
        // A trench straight out from the creek bank at x = 40, dug to bedrock or 4 m. At this seed the bank's
        // bedrock lies 2-3 m below the creek surface, so a working trench must fill from the creek.
        MineWorld dug = MineWorlds.Flowing();
        MineWorld control = MineWorlds.Flowing();
        IReadOnlyTerrain terrain = dug.Terrain;
        int cz = terrain.CreekCenterZ(40);
        int edge = TestContent.Real.Terrain.ChannelHalfWidthCells + 1;
        (int X, int Z)[] trench = Enumerable.Range(edge, 6).Select(d => (40, cz - d)).ToArray();

        foreach ((int x, int z) in trench)
        {
            dug.Sim.Enqueue(new DigCommand(x, z, 0, 400, dug.DebugDigger));
        }

        dug.StepUntilDugOut();
        int creekSurfaceMm = terrain.SurfaceHeightCm(40, cz) * 10 + dug.Water.DepthMm(40, cz);
        Assert.All(trench, c => Assert.True(terrain.SurfaceHeightCm(c.X, c.Z) * 10 < creekSurfaceMm, "Trench bottom must be below the creek"));

        dug.Step(300);
        control.Step(300 + 1);

        int[] depths = trench.Select(c => dug.Water.DepthMm(c.X, c.Z)).ToArray();
        _output.WriteLine("Trench depths mm, creek outward: " + string.Join(" ", depths));
        Assert.All(depths, d => Assert.True(d > WetMm, $"Trench cell dry: {string.Join(" ", depths)}"));
        Assert.All(trench, c => Assert.True(control.Water.DepthMm(c.X, c.Z) <= WetMm, "Undug bank should stay dry"));
    }

    [Fact]
    public void GroundCacheFollowsDigging()
    {
        MineWorld world = MineWorlds.Dry();
        world.Sim.Enqueue(new DigCommand(64, 64, 3, 250, world.DebugDigger));
        world.Sim.Enqueue(new DigCommand(10, world.Terrain.CreekCenterZ(10), 2, 100, world.DebugDigger));
        for (int tick = 0; tick < 30; tick++)
        {
            world.Step(1);
            Assert.True(world.WaterSystem().GroundMatchesTerrain(), $"Ground cache stale after tick {tick}");
        }
    }

    [Fact]
    public void DryWorldStaysDryWithoutInflow()
    {
        GameContent noInflow = ContentLoader.Load(TestContent.WaterWith(r =>
        {
            r["sourceInflowMmPerStep"] = 0;
            r["warmupSteps"] = 0;
        }));
        MineWorld world = MineWorld.Create(1, noInflow);
        world.Step(50);
        Assert.Equal(0, world.Water.TotalMm);
        Assert.Equal(0, world.Water.AddedMm);
    }
}
