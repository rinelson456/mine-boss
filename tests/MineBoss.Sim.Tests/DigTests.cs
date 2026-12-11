using MineBoss.Sim;
using MineBoss.Sim.Tests.TestWorld;

namespace MineBoss.Sim.Tests;

public class DigTests
{
    private const long CellAreaCm2 = 100 * 100;

    // A bank cell (full layer stack, topsoil on top) and a channel cell (gravel on top).
    private static (int X, int Z) Bank(MineWorld world) => (40, world.Terrain.CreekCenterZ(40) - 6);

    private static (int X, int Z) Channel(MineWorld world) => (40, world.Terrain.CreekCenterZ(40));

    [Fact]
    public void DigRemovesLayersTopDownAndTalliesVolume()
    {
        MineWorld world = MineWorlds.Dry();
        IReadOnlyTerrain terrain = world.Terrain;
        (int x, int z) = Bank(world);
        int[] before = Enumerable.Range(0, terrain.LayerCount - 1).Select(l => terrain.ThicknessCm(x, z, l)).ToArray();
        int surfaceBefore = terrain.SurfaceHeightCm(x, z);

        // Through all the topsoil and 25 cm into the overburden.
        int depth = before[0] + 25;
        world.Sim.Enqueue(new DigCommand(x, z, 0, depth, world.DebugDigger));
        world.StepUntilDugOut();

        Assert.Equal(0, terrain.ThicknessCm(x, z, 0));
        Assert.Equal(before[1] - 25, terrain.ThicknessCm(x, z, 1));
        Assert.Equal(before[2], terrain.ThicknessCm(x, z, 2));
        Assert.Equal(surfaceBefore - depth, terrain.SurfaceHeightCm(x, z));
        Assert.Equal(1, terrain.ExposedLayer(x, z));

        Assert.Equal(before[0] * CellAreaCm2, terrain.RemovedVolumeCm3(0));
        Assert.Equal(25 * CellAreaCm2, terrain.RemovedVolumeCm3(1));
        Assert.Equal(0, terrain.RemovedVolumeCm3(2));
    }

    [Fact]
    public void RemovedVolumeMatchesTheHoleDug()
    {
        MineWorld world = MineWorlds.Dry();
        IReadOnlyTerrain terrain = world.Terrain;
        long groundBefore = TotalSurfaceCm(terrain);

        world.Sim.Enqueue(new DigCommand(60, 40, 2, 180, world.DebugDigger));
        world.StepUntilDugOut();

        long removed = Enumerable.Range(0, terrain.LayerCount).Sum(l => terrain.RemovedVolumeCm3(l));
        Assert.Equal((groundBefore - TotalSurfaceCm(terrain)) * CellAreaCm2, removed);
        Assert.Equal(13 * 180 * CellAreaCm2, removed); // radius 2 covers 13 cells
    }

    [Fact]
    public void DiggingStopsAtBedrock()
    {
        MineWorld world = MineWorlds.Dry();
        IReadOnlyTerrain terrain = world.Terrain;
        (int x, int z) = Bank(world);
        int bedrock = terrain.BedrockTopCm(x, z);

        world.Sim.Enqueue(new DigCommand(x, z, 0, DigCommand.MaxDepthCm, world.DebugDigger));
        world.StepUntilDugOut();

        Assert.Equal(0, world.OpenDigOrders());
        Assert.Equal(bedrock, terrain.SurfaceHeightCm(x, z));
        Assert.Equal(bedrock, terrain.BedrockTopCm(x, z));
        Assert.Equal(terrain.LayerCount - 1, terrain.ExposedLayer(x, z));
        Assert.Equal(0, terrain.RemovedVolumeCm3(terrain.LayerCount - 1));

        // Nothing more to dig there.
        world.Sim.Enqueue(new DigCommand(x, z, 0, 50, world.DebugDigger));
        world.Step(1);
        Assert.False(world.Sim.CommandLog[^1].Result.Applied);
        Assert.Equal(bedrock, terrain.SurfaceHeightCm(x, z));
    }

    [Fact]
    public void HarderMaterialDigsSlower()
    {
        // The same effort removes 1 cm of topsoil (hardness 1) per unit, but only 1 cm of gravel
        // (hardness 4) per 4 units.
        MineWorld world = MineWorlds.Dry();
        IReadOnlyTerrain terrain = world.Terrain;
        EntityId crew = world.AddEffortSource(20);
        (int bx, int bz) = Bank(world);
        (int cx, int cz) = Channel(world);
        Assert.True(terrain.ThicknessCm(bx, bz, 0) >= 20, "Test needs 20 cm of topsoil at the bank cell");

        EntityId otherCrew = world.AddEffortSource(20);
        int bankBefore = terrain.SurfaceHeightCm(bx, bz);
        int channelBefore = terrain.SurfaceHeightCm(cx, cz);
        world.Sim.Enqueue(new DigCommand(bx, bz, 0, 100, crew));
        world.Sim.Enqueue(new DigCommand(cx, cz, 0, 100, otherCrew));
        world.Step(1);

        int hardness = TestContent.Real.Material("gravel").Hardness;
        Assert.Equal(20, bankBefore - terrain.SurfaceHeightCm(bx, bz));
        Assert.Equal(20 / hardness, channelBefore - terrain.SurfaceHeightCm(cx, cz));
    }

    [Fact]
    public void LeftoverEffortCarriesOverBetweenTicks()
    {
        // 10 effort per tick on gravel (hardness 4): 2 cm with 2 left over, then 12 buys 3 cm, and so on.
        // Over N ticks exactly floor(10N / 4) cm come out: no effort is lost to rounding.
        MineWorld world = MineWorlds.Dry();
        IReadOnlyTerrain terrain = world.Terrain;
        (int x, int z) = Channel(world);
        EntityId crew = world.AddEffortSource(10);
        int before = terrain.SurfaceHeightCm(x, z);
        world.Sim.Enqueue(new DigCommand(x, z, 0, 40, crew));

        int[] expected = { 2, 5, 7, 10, 12 };
        foreach (int cm in expected)
        {
            world.Step(1);
            Assert.Equal(cm, before - terrain.SurfaceHeightCm(x, z));
        }
    }

    [Fact]
    public void EachLayerIsChargedAtItsOwnHardness()
    {
        // Effort for all the topsoil (hardness 1) plus 7: buys 2 cm of overburden (hardness 3), 1 carried.
        MineWorld world = MineWorlds.Dry();
        IReadOnlyTerrain terrain = world.Terrain;
        (int x, int z) = Bank(world);
        int topsoil = terrain.ThicknessCm(x, z, 0);
        int overburdenHardness = TestContent.Real.Material("overburden").Hardness;
        EntityId crew = world.AddEffortSource(topsoil + 7);
        int before = terrain.SurfaceHeightCm(x, z);

        world.Sim.Enqueue(new DigCommand(x, z, 0, 500, crew));
        world.Step(1);

        Assert.Equal(topsoil + 7 / overburdenHardness, before - terrain.SurfaceHeightCm(x, z));
        Assert.Equal(7 % overburdenHardness, OrderAt(world, x, z).EffortCarry);
    }

    [Fact]
    public void SourceWorksItsOrdersOneAfterAnother()
    {
        // 30 effort on three 10 cm topsoil orders: each finishes in id order and passes its leftover on,
        // so all three are dug this tick.
        MineWorld world = MineWorlds.Dry();
        IReadOnlyTerrain terrain = world.Terrain;
        int cz = world.Terrain.CreekCenterZ(40);
        (int X, int Z)[] cells = { (40, cz - 6), (41, cz - 6), (42, cz - 6) };
        EntityId crew = world.AddEffortSource(30);
        int[] before = cells.Select(c => terrain.SurfaceHeightCm(c.X, c.Z)).ToArray();
        foreach ((int x, int z) in cells)
        {
            world.Sim.Enqueue(new DigCommand(x, z, 0, 10, crew));
        }

        world.Step(1);

        int[] dug = cells.Select((c, i) => before[i] - terrain.SurfaceHeightCm(c.X, c.Z)).ToArray();
        Assert.Equal(new[] { 10, 10, 10 }, dug);

        // With 15 effort: the first finishes with 5 left, which buys 5 cm of the second; the third gets nothing.
        MineWorld second = MineWorlds.Dry();
        EntityId small = second.AddEffortSource(15);
        foreach ((int x, int z) in cells)
        {
            second.Sim.Enqueue(new DigCommand(x, z, 0, 10, small));
        }

        second.Step(1);
        int[] dugSecond = cells.Select((c, i) => before[i] - second.Terrain.SurfaceHeightCm(c.X, c.Z)).ToArray();
        Assert.Equal(new[] { 10, 5, 0 }, dugSecond);
    }

    [Fact]
    public void SourcesDoNotShareEffort()
    {
        MineWorld world = MineWorlds.Dry();
        IReadOnlyTerrain terrain = world.Terrain;
        int cz = world.Terrain.CreekCenterZ(40);
        EntityId a = world.AddEffortSource(5);
        EntityId b = world.AddEffortSource(5);
        int beforeA = terrain.SurfaceHeightCm(40, cz - 6);
        int beforeB = terrain.SurfaceHeightCm(41, cz - 6);
        world.Sim.Enqueue(new DigCommand(40, cz - 6, 0, 10, a));
        world.Sim.Enqueue(new DigCommand(41, cz - 6, 0, 10, b));
        world.Step(1);

        Assert.Equal(5, beforeA - terrain.SurfaceHeightCm(40, cz - 6));
        Assert.Equal(5, beforeB - terrain.SurfaceHeightCm(41, cz - 6));
    }

    [Fact]
    public void OrderWithoutASourceWaits()
    {
        MineWorld world = MineWorlds.Dry();
        (int x, int z) = Bank(world);
        EntityId crew = world.AddEffortSource(10);
        world.Sim.Enqueue(new DigCommand(x, z, 0, 50, crew));
        world.Step(1);
        int after = world.Terrain.SurfaceHeightCm(x, z);

        world.Sim.World.Entities.Destroy(crew);
        world.Step(5);

        Assert.Equal(after, world.Terrain.SurfaceHeightCm(x, z));
        Assert.Equal(1, world.OpenDigOrders());
    }

    [Fact]
    public void RepeatedCommandDeepensTheOpenOrder()
    {
        MineWorld world = MineWorlds.Dry();
        (int x, int z) = Bank(world);
        EntityId crew = world.AddEffortSource(1);
        world.Sim.Enqueue(new DigCommand(x, z, 0, 30, crew));
        world.Sim.Enqueue(new DigCommand(x, z, 0, 20, crew));
        world.Step(1);

        Assert.Equal(1, world.OpenDigOrders());
        Assert.Equal(49, OrderAt(world, x, z).RemainingCm); // 50 ordered, 1 cm of topsoil dug
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 5)]
    [InlineData(2, 13)]
    public void RadiusCoversACircleOfCells(int radius, int cells)
    {
        MineWorld world = MineWorlds.Dry();
        EntityId crew = world.AddEffortSource(1);
        world.Sim.Enqueue(new DigCommand(60, 30, radius, 10, crew));
        world.Step(1);
        Assert.Equal(cells, world.OpenDigOrders());
    }

    [Fact]
    public void RadiusIsClippedAtTheMapEdge()
    {
        MineWorld world = MineWorlds.Dry();
        EntityId crew = world.AddEffortSource(1);
        world.Sim.Enqueue(new DigCommand(0, 0, 1, 10, crew));
        world.Step(1);
        Assert.Equal(3, world.OpenDigOrders());
    }

    [Fact]
    public void InvalidCommandsAreRejected()
    {
        MineWorld world = MineWorlds.Dry();
        EntityId notASource = world.Sim.World.Entities.Create();
        ISimCommand[] commands =
        {
            new DigCommand(-1, 5, 0, 10, world.DebugDigger),
            new DigCommand(5, 128, 0, 10, world.DebugDigger),
            new DigCommand(5, 5, -1, 10, world.DebugDigger),
            new DigCommand(5, 5, DigCommand.MaxRadiusCells + 1, 10, world.DebugDigger),
            new DigCommand(5, 5, 0, 0, world.DebugDigger),
            new DigCommand(5, 5, 0, DigCommand.MaxDepthCm + 1, world.DebugDigger),
            new DigCommand(5, 5, 0, 10, notASource),
            new DigCommand(5, 5, 0, 10, new EntityId(9999)),
        };
        foreach (ISimCommand command in commands)
        {
            world.Sim.Enqueue(command);
        }

        world.Step(1);
        Assert.All(world.Sim.CommandLog, r => Assert.False(r.Result.Applied));
        Assert.Equal(0, world.OpenDigOrders());
    }

    [Fact]
    public void ChangedCellsListsThisTicksDigsSortedAndOnce()
    {
        MineWorld world = MineWorlds.Dry();
        IReadOnlyTerrain terrain = world.Terrain;
        // Enqueued high cell first, so the dig order doesn't hand us a sorted list by accident.
        world.Sim.Enqueue(new DigCommand(70, 50, 0, 5, world.DebugDigger));
        world.Sim.Enqueue(new DigCommand(30, 20, 1, 5, world.DebugDigger));
        world.Step(1);

        int[] expected = new[] { (30, 19), (29, 20), (30, 20), (31, 20), (30, 21), (70, 50) }
            .Select(c => c.Item2 * terrain.Width + c.Item1).OrderBy(i => i).ToArray();
        Assert.Equal(expected, terrain.ChangedCells);

        world.Step(1);
        Assert.Empty(terrain.ChangedCells);
    }

    [Fact]
    public void CellDugOverSeveralTicksIsReportedEachTick()
    {
        MineWorld world = MineWorlds.Dry();
        (int x, int z) = Bank(world);
        EntityId crew = world.AddEffortSource(5);
        world.Sim.Enqueue(new DigCommand(x, z, 0, 15, crew));
        int cell = z * world.Terrain.Width + x;
        for (int tick = 0; tick < 3; tick++)
        {
            world.Step(1);
            Assert.Equal(new[] { cell }, world.Terrain.ChangedCells);
        }

        world.Step(1);
        Assert.Empty(world.Terrain.ChangedCells);
    }

    [Fact]
    public void DigOrdersAreInTheStateHash()
    {
        MineWorld a = MineWorlds.Dry();
        MineWorld b = MineWorlds.Dry();
        EntityId crewA = a.AddEffortSource(1);
        EntityId crewB = b.AddEffortSource(1);
        a.Sim.Enqueue(new DigCommand(60, 30, 0, 10, crewA));
        b.Sim.Enqueue(new DigCommand(60, 30, 0, 20, crewB));
        a.Step(1);
        b.Step(1);

        // Same ground so far (1 cm each), but different work still to do.
        Assert.Equal(a.TerrainHash(), b.TerrainHash());
        Assert.NotEqual(a.Sim.StateHash(), b.Sim.StateHash());
    }

    private static DigOrder OrderAt(MineWorld world, int x, int z)
    {
        ComponentStore<DigOrder> orders = world.Sim.World.Entities.Store<DigOrder>();
        foreach (EntityId id in orders)
        {
            DigOrder order = orders.Get(id);
            if (order.X == x && order.Z == z)
            {
                return order;
            }
        }

        throw new InvalidOperationException($"No dig order at ({x}, {z}).");
    }

    private static long TotalSurfaceCm(IReadOnlyTerrain terrain)
    {
        long total = 0;
        for (int z = 0; z < terrain.Depth; z++)
        {
            for (int x = 0; x < terrain.Width; x++)
            {
                total += terrain.SurfaceHeightCm(x, z);
            }
        }

        return total;
    }
}
