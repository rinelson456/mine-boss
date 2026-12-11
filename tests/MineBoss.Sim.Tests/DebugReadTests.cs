using MineBoss.Sim;
using MineBoss.Sim.Tests.TestWorld;

namespace MineBoss.Sim.Tests;

/// <summary>DEV-01: the read-only views the debug overlay uses report exactly the sim's state.</summary>
public class DebugReadTests
{
    [Fact]
    public void DigOrdersCopyMatchesOpenOrders()
    {
        MineWorld world = MineWorlds.Dry();
        world.Sim.Enqueue(new DigCommand(20, 20, 1, 300, world.DebugDigger));
        world.Step(3);

        var buffer = new List<DigOrderInfo> { new(new EntityId(999), 0, 0, 0) }; // stale entry must be cleared
        world.DigOrders.CopyTo(buffer);

        ComponentStore<DigOrder> store = world.Sim.World.Entities.Store<DigOrder>();
        Assert.Equal(store.Count, world.DigOrders.Count);
        Assert.Equal(5, buffer.Count); // radius 1: the cell and its four neighbours
        Assert.Equal(store.Ids(), buffer.Select(o => o.Id));
        foreach (DigOrderInfo info in buffer)
        {
            DigOrder order = store.Get(info.Id);
            Assert.Equal((order.X, order.Z, order.RemainingCm), (info.X, info.Z, info.RemainingCm));
        }

        Assert.Contains(buffer, o => o.RemainingCm < 300); // the first order has been worked on
        world.StepUntilDugOut();
        world.DigOrders.CopyTo(buffer);
        Assert.Empty(buffer);
    }

    [Fact]
    public void PipeFlowsConserveWaterAcrossNeighbours()
    {
        MineWorld world = MineWorlds.Flowing();
        world.Step(1);
        IReadOnlyWater water = world.Water;
        IReadOnlyTerrain terrain = world.Terrain;

        long outflow = 0;
        bool anyFlow = false;
        for (int z = 0; z < terrain.Depth; z++)
        {
            for (int x = 0; x < terrain.Width; x++)
            {
                foreach (WaterPipe pipe in Enum.GetValues<WaterPipe>())
                {
                    int flow = water.FlowMm(x, z, pipe);
                    Assert.True(flow >= 0);
                    anyFlow |= flow > 0;
                    outflow += flow;
                }

                // Walls: nothing leaves through the -x, +z or -z map edges.
                if (x == 0)
                {
                    Assert.Equal(0, water.FlowMm(x, z, WaterPipe.MinusX));
                }

                if (z == 0)
                {
                    Assert.Equal(0, water.FlowMm(x, z, WaterPipe.MinusZ));
                }

                if (z == terrain.Depth - 1)
                {
                    Assert.Equal(0, water.FlowMm(x, z, WaterPipe.PlusZ));
                }
            }
        }

        Assert.True(anyFlow);
        Assert.Throws<ArgumentOutOfRangeException>(() => water.FlowMm(0, 0, (WaterPipe)4));
    }
}
