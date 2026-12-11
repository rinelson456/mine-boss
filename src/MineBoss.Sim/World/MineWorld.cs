using System.Diagnostics;

namespace MineBoss.Sim;

/// <summary>
/// Builds the game world: components, systems in their fixed order, generated terrain, the debug
/// auto-digger and a warmed-up creek. The game and the tests both start here, so they run the same world.
/// Loading (ARC-07) builds the same components and systems and reads the saved state over them.
/// </summary>
public sealed class MineWorld
{
    private MineWorld(Simulation sim, EntityId debugDigger)
    {
        Sim = sim;
        Terrain = sim.World.System<TerrainSystem>();
        Water = sim.World.System<WaterSystem>();
        DigOrders = new DigOrderReader(sim.World.Entities.Store<DigOrder>());
        DebugDigger = debugDigger;
    }

    /// <summary>Every command type the game can enqueue, with its save name. Pending commands are saved.</summary>
    public static CommandCodecs Commands { get; } = new CommandCodecs()
        .Register<DigCommand>("dig", DigCommand.Write, DigCommand.Read);

    public Simulation Sim { get; }

    public IReadOnlyTerrain Terrain { get; }

    public IReadOnlyWater Water { get; }

    /// <summary>Open dig orders, read-only, for the debug overlay.</summary>
    public IReadOnlyDigOrders DigOrders { get; }

    /// <summary>The effort source for debug digging until workers exist (milestone 3).</summary>
    public EntityId DebugDigger { get; }

    /// <summary>Wall-clock time spent generating terrain. Diagnostics only: never feeds sim state.</summary>
    public TimeSpan GenerationTime { get; private init; }

    /// <summary>Wall-clock time spent on the water warm-up. Diagnostics only: never feeds sim state.</summary>
    public TimeSpan WarmUpTime { get; private init; }

    /// <summary>Wall-clock time spent loading, for a loaded world. Diagnostics only.</summary>
    public TimeSpan LoadTime { get; private init; }

    public static MineWorld Create(ulong seed, GameContent content)
    {
        var clock = Stopwatch.StartNew();
        TimeSpan generation = TimeSpan.Zero;
        Simulation sim = Build(seed, content, (terrain, random) =>
        {
            TerrainGenerator.Generate(terrain, content, random.Get(TerrainGenerator.StreamName));
            generation = clock.Elapsed;
            return TerrainGenerator.SourceCells(terrain, content.Terrain);
        });

        // Created first, so it is always the lowest-id effort source; Load relies on that.
        EntityRegistry entities = sim.World.Entities;
        EntityId debugDigger = entities.Create();
        entities.Add(debugDigger, new DigEffortSource { EffortPerTick = content.Terrain.DebugDigEffortPerTick });

        clock.Restart();
        sim.World.System<WaterSystem>().WarmUp(content.Water.WarmupSteps);
        TimeSpan warmUp = clock.Elapsed;

        return new MineWorld(sim, debugDigger) { GenerationTime = generation, WarmUpTime = warmUp };
    }

    /// <summary>Writes a save of the world as it stands. Call between ticks.</summary>
    public void Save(Stream output) => SaveGame.Save(Sim, Commands, output);

    /// <summary>
    /// Loads a save made with the same content. Throws <see cref="SaveLoadException"/> with a reason the
    /// player can read if the file is damaged, from another version or made with other content.
    /// No terrain generation or water warm-up: all of that state comes from the save.
    /// </summary>
    public static MineWorld Load(Stream input, GameContent content)
    {
        var clock = Stopwatch.StartNew();
        Simulation sim = SaveGame.Load(input, content, Commands, seed => Build(seed, content, (_, _) => Array.Empty<int>()));

        EntityId? debugDigger = null;
        foreach (EntityId id in sim.World.Entities.Store<DigEffortSource>())
        {
            debugDigger = id;
            break;
        }

        if (debugDigger is null)
        {
            throw new SaveLoadException("The save has no debug digger (no digging effort source).");
        }

        return new MineWorld(sim, debugDigger.Value) { LoadTime = clock.Elapsed };
    }

    /// <summary>Components and systems, the same for a new world and a loaded one.</summary>
    private static Simulation Build(
        ulong seed,
        GameContent content,
        Func<TerrainSystem, RandomStreams, IReadOnlyList<int>> prepareTerrain)
    {
        var sim = new Simulation(seed, content);
        EntityRegistry entities = sim.World.Entities;
        entities.Register<DigOrder>("dig_order");
        entities.Register<DigEffortSource>("dig_effort_source");

        var terrain = new TerrainSystem(content);
        IReadOnlyList<int> sourceCells = prepareTerrain(terrain, sim.World.Random);
        var water = new WaterSystem(terrain, content.Water, sourceCells);

        // Order matters: terrain starts the tick's change set, digging changes the ground, then water
        // refreshes the changed cells and flows over the new ground in the same tick.
        sim.AddSystem(terrain);
        sim.AddSystem(new DigSystem());
        sim.AddSystem(water);
        return sim;
    }
}
