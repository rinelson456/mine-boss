using MineBoss.Sim;

namespace MineBoss.Sim.Tests.TestWorld;

public static class TestWorlds
{
    public const int MapSize = 64;
    public const int WalkerCount = 12;

    public static Simulation Create(ulong seed) => Create(seed, TestContent.Real);

    public static Simulation Create(ulong seed, GameContent content)
    {
        var sim = new Simulation(seed, content);
        EntityRegistry entities = sim.World.Entities;
        entities.Register<Position>("position");
        entities.Register<WalkTarget>("walk_target");
        entities.Register<GoldPouch>("gold_pouch");

        sim.AddSystem(new WalkerSystem(sim.World.Random, MapSize));
        sim.AddSystem(new GoldFindSystem(sim.World.Random));

        SimRandom spawn = sim.World.Random.Get("walker-spawn");
        for (int i = 0; i < WalkerCount; i++)
        {
            EntityId walker = entities.Create();
            entities.Add(walker, new Position(spawn.NextInt(MapSize), spawn.NextInt(MapSize)));
            entities.Add(walker, new GoldPouch());
        }

        return sim;
    }

    /// <summary>
    /// Runs a scripted session, enqueuing commands as a player would between frames,
    /// and returns the state hash after every tick.
    /// </summary>
    public static ulong[] RunScripted(ulong seed, int ticks, IReadOnlyDictionary<long, ISimCommand[]> script) =>
        RunScripted(Create(seed), ticks, script);

    public static ulong[] RunScripted(Simulation sim, int ticks, IReadOnlyDictionary<long, ISimCommand[]> script)
    {
        var hashes = new ulong[ticks];
        for (int i = 0; i < ticks; i++)
        {
            if (script.TryGetValue(sim.Tick, out ISimCommand[]? commands))
            {
                foreach (ISimCommand command in commands)
                {
                    sim.Enqueue(command);
                }
            }

            sim.Step();
            hashes[i] = sim.StateHash();
        }

        return hashes;
    }
}
