using MineBoss.Sim;

namespace MineBoss.Sim.Tests.TestWorld;

/// <summary>
/// Test-only stand-in for real systems: prospectors wandering a grid. Walkers with a target head
/// for it most ticks; the rest of the time they step randomly. State lives in components; the
/// system only holds its random stream.
/// </summary>
public sealed class WalkerSystem : ISimSystem
{
    public const string StreamName = "walkers";

    private readonly SimRandom _random;

    public WalkerSystem(RandomStreams streams, int mapSize)
    {
        _random = streams.Get(StreamName);
        MapSize = mapSize;
    }

    public string Name => "Walkers";

    public int MapSize { get; }

    public bool OnMap(int x, int z) => x >= 0 && z >= 0 && x < MapSize && z < MapSize;

    public void Step(SimWorld world)
    {
        ComponentStore<Position> positions = world.Entities.Store<Position>();
        ComponentStore<WalkTarget> targets = world.Entities.Store<WalkTarget>();
        foreach (EntityId walker in positions)
        {
            ref Position position = ref positions.Get(walker);
            int dx;
            int dz;
            if (targets.TryGet(walker, out WalkTarget target) && _random.Chance(3, 4))
            {
                dx = Math.Sign(target.X - position.X);
                dz = Math.Sign(target.Z - position.Z);
            }
            else
            {
                dx = _random.NextInt(-1, 2);
                dz = _random.NextInt(-1, 2);
            }

            position.X = Math.Clamp(position.X + dx, 0, MapSize - 1);
            position.Z = Math.Clamp(position.Z + dz, 0, MapSize - 1);
        }
    }

    // All state is in components; nothing of the system's own to hash.
    public void AppendHash(StateHasher hasher)
    {
    }

    public void WriteState(SaveWriter writer)
    {
    }

    public void ReadState(SaveReader reader)
    {
    }
}
