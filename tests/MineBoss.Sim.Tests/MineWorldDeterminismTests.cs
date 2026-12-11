using MineBoss.Sim;
using MineBoss.Sim.Tests.TestWorld;

namespace MineBoss.Sim.Tests;

/// <summary>ARC-03 for the real world: terrain, digging and water, same seed and commands, tick by tick.</summary>
public class MineWorldDeterminismTests
{
    private const int Ticks = 1000;

    // Digs across the creek, a trench off the bank, a deep pit to bedrock and a repeated dig that
    // deepens an open order, plus one rejected command.
    private static Dictionary<long, Func<MineWorld, ISimCommand>[]> Script() => new()
    {
        [5] = new Func<MineWorld, ISimCommand>[] { w => new DigCommand(40, w.Terrain.CreekCenterZ(40), 2, 150, w.DebugDigger) },
        [50] = new Func<MineWorld, ISimCommand>[]
        {
            w => new DigCommand(40, w.Terrain.CreekCenterZ(40) - 4, 1, 400, w.DebugDigger),
            w => new DigCommand(40, w.Terrain.CreekCenterZ(40) - 6, 1, 400, w.DebugDigger),
        },
        [200] = new Func<MineWorld, ISimCommand>[] { w => new DigCommand(90, 20, 3, DigCommand.MaxDepthCm, w.DebugDigger) },
        // While the pit is still being dug: deepens its open order rather than adding one.
        [210] = new Func<MineWorld, ISimCommand>[] { w => new DigCommand(90, 20, 0, 100, w.DebugDigger) },
        [400] = new Func<MineWorld, ISimCommand>[] { w => new DigCommand(500, 0, 0, 10, w.DebugDigger) },
        [600] = new Func<MineWorld, ISimCommand>[] { w => new DigCommand(100, w.Terrain.CreekCenterZ(100), 4, 300, w.DebugDigger) },
    };

    private static ulong[] Run(MineWorld world)
    {
        Dictionary<long, Func<MineWorld, ISimCommand>[]> script = Script();
        var hashes = new ulong[Ticks];
        for (int i = 0; i < Ticks; i++)
        {
            if (script.TryGetValue(world.Sim.Tick, out Func<MineWorld, ISimCommand>[]? commands))
            {
                foreach (Func<MineWorld, ISimCommand> make in commands)
                {
                    world.Sim.Enqueue(make(world));
                }
            }

            world.Sim.Step();
            hashes[i] = world.Sim.StateHash();
        }

        return hashes;
    }

    [Fact]
    public void SameSeedAndCommandsGiveIdenticalHashesEveryTick()
    {
        ulong[] first = Run(MineWorlds.Flowing());
        ulong[] second = Run(MineWorlds.Flowing());
        for (int tick = 0; tick < Ticks; tick++)
        {
            Assert.True(first[tick] == second[tick], $"State diverged at tick {tick}: {first[tick]:X16} vs {second[tick]:X16}");
        }
    }

    [Fact]
    public void ScriptReallyDigsAndWaterReallyMoves()
    {
        // Guards against a determinism test that passes because nothing happens.
        MineWorld world = MineWorlds.Flowing();
        long drainedBefore = world.Water.DrainedMm;
        Run(world);

        IReadOnlyTerrain terrain = world.Terrain;
        Assert.True(Enumerable.Range(0, terrain.LayerCount).Sum(l => terrain.RemovedVolumeCm3(l)) > 0);
        Assert.Equal(terrain.BedrockTopCm(90, 20), terrain.SurfaceHeightCm(90, 20));
        Assert.True(world.Water.DrainedMm > drainedBefore);
        Assert.Single(world.Sim.CommandLog, r => !r.Result.Applied);
        Assert.True(world.WaterSystem().GroundMatchesTerrain());
    }

    [Fact]
    public void DifferentSeedGivesDifferentHashes()
    {
        Assert.NotEqual(MineWorlds.Dry(1849).Sim.StateHash(), MineWorlds.Dry(1850).Sim.StateHash());
    }

    [Fact]
    public void WaterTuningChangesTheHashFromTheStart()
    {
        GameContent tuned = ContentLoader.Load(TestContent.WaterWith(r =>
        {
            r["gainPermille"] = 251;
            r["warmupSteps"] = 0;
        }));
        Assert.NotEqual(MineWorlds.Dry().Sim.StateHash(), MineWorld.Create(MineWorlds.Seed, tuned).Sim.StateHash());
    }
}
