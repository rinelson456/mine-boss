using MineBoss.Sim;

namespace MineBoss.Sim.Tests.TestWorld;

/// <summary>Real mine worlds for terrain, digging and water tests.</summary>
public static class MineWorlds
{
    public const ulong Seed = 1849;

    // Most tests don't need a flowing creek, and the warm-up costs about a second per world in Debug.
    private static readonly Lazy<GameContent> LazyNoWarmUp = new(() =>
        ContentLoader.Load(TestContent.WaterWith(root => root["warmupSteps"] = 0)));

    public static GameContent NoWarmUpContent => LazyNoWarmUp.Value;

    /// <summary>A world with dry ground: generated terrain, no water yet.</summary>
    public static MineWorld Dry(ulong seed = Seed) => MineWorld.Create(seed, NoWarmUpContent);

    /// <summary>A world with the creek warmed up, as the game starts.</summary>
    public static MineWorld Flowing(ulong seed = Seed) => MineWorld.Create(seed, TestContent.Real);

    public static TerrainSystem Terrain(this MineWorld world) => world.Sim.World.System<TerrainSystem>();

    public static WaterSystem WaterSystem(this MineWorld world) => world.Sim.World.System<WaterSystem>();

    public static int OpenDigOrders(this MineWorld world) => world.Sim.World.Entities.Store<DigOrder>().Count;

    /// <summary>Steps until every dig order is finished (or the limit is hit, which fails the caller's checks).</summary>
    public static void StepUntilDugOut(this MineWorld world, int maxTicks = 2000)
    {
        // Always step once: freshly enqueued commands only become orders when a tick applies them.
        world.Sim.Step();
        for (int i = 1; i < maxTicks && world.OpenDigOrders() > 0; i++)
        {
            world.Sim.Step();
        }
    }

    public static void Step(this MineWorld world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Sim.Step();
        }
    }

    /// <summary>A new effort source with its own rate, for tests that need exact effort.</summary>
    public static EntityId AddEffortSource(this MineWorld world, int effortPerTick)
    {
        EntityRegistry entities = world.Sim.World.Entities;
        EntityId source = entities.Create();
        entities.Add(source, new DigEffortSource { EffortPerTick = effortPerTick });
        return source;
    }

    public static ulong TerrainHash(this MineWorld world)
    {
        var hasher = new StateHasher();
        world.Terrain().AppendHash(hasher);
        return hasher.Value;
    }
}
