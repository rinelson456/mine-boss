using System.Diagnostics;

namespace MineBoss.Sim;

/// <summary>
/// Builds the game world: components, systems in their fixed order, generated terrain, the debug
/// auto-digger and a warmed-up creek. The game and the tests both start here, so they run the same world.
/// </summary>
public sealed class MineWorld
{
    private MineWorld(Simulation sim, TerrainSystem terrain, WaterSystem water, EntityId debugDigger)
    {
        Sim = sim;
        Terrain = terrain;
        Water = water;
        DebugDigger = debugDigger;
    }

    public Simulation Sim { get; }

    public IReadOnlyTerrain Terrain { get; }

    public IReadOnlyWater Water { get; }

    /// <summary>The effort source for debug digging until workers exist (milestone 3).</summary>
    public EntityId DebugDigger { get; }

    /// <summary>Wall-clock time spent generating terrain. Diagnostics only: never feeds sim state.</summary>
    public TimeSpan GenerationTime { get; private init; }

    /// <summary>Wall-clock time spent on the water warm-up. Diagnostics only: never feeds sim state.</summary>
    public TimeSpan WarmUpTime { get; private init; }

    public static MineWorld Create(ulong seed, GameContent content)
    {
        var sim = new Simulation(seed, content);
        EntityRegistry entities = sim.World.Entities;
        entities.Register<DigOrder>("dig_order");
        entities.Register<DigEffortSource>("dig_effort_source");

        var clock = Stopwatch.StartNew();
        var terrain = new TerrainSystem(content);
        TerrainGenerator.Generate(terrain, content, sim.World.Random.Get(TerrainGenerator.StreamName));
        TimeSpan generation = clock.Elapsed;

        var water = new WaterSystem(terrain, content.Water, TerrainGenerator.SourceCells(terrain, content.Terrain));

        // Order matters: terrain starts the tick's change set, digging changes the ground, then water
        // refreshes the changed cells and flows over the new ground in the same tick.
        sim.AddSystem(terrain);
        sim.AddSystem(new DigSystem());
        sim.AddSystem(water);

        EntityId debugDigger = entities.Create();
        entities.Add(debugDigger, new DigEffortSource { EffortPerTick = content.Terrain.DebugDigEffortPerTick });

        clock.Restart();
        water.WarmUp(content.Water.WarmupSteps);
        TimeSpan warmUp = clock.Elapsed;

        return new MineWorld(sim, terrain, water, debugDigger) { GenerationTime = generation, WarmUpTime = warmUp };
    }
}
