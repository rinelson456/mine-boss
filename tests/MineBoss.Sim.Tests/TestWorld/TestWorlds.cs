using MineBoss.Sim;

namespace MineBoss.Sim.Tests.TestWorld;

public static class TestWorlds
{
    public const int MapSize = 64;
    public const int WalkerCount = 12;

    public static Simulation Create(ulong seed)
    {
        var sim = new Simulation(seed);
        sim.AddSystem(new WalkerSystem(sim.World.Random, WalkerCount, MapSize));
        sim.AddSystem(new GoldFindSystem(sim.World.Random));
        return sim;
    }

    /// <summary>
    /// Runs a scripted session, enqueuing commands as a player would between frames,
    /// and returns the state hash after every tick.
    /// </summary>
    public static ulong[] RunScripted(ulong seed, int ticks, IReadOnlyDictionary<long, ISimCommand[]> script)
    {
        Simulation sim = Create(seed);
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
