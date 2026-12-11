using MineBoss.Sim;

namespace MineBoss.Sim.Tests.TestWorld;

/// <summary>
/// Test-only: each tick, each walker has a small chance of finding gold, more near the map centre.
/// Reads another system's state and uses its own random stream, like real systems will.
/// </summary>
public sealed class GoldFindSystem : ISimSystem
{
    public const string StreamName = "gold-finds";

    private readonly SimRandom _random;

    public GoldFindSystem(RandomStreams streams)
    {
        _random = streams.Get(StreamName);
    }

    public string Name => "GoldFinds";

    public long TotalGrains { get; private set; }

    public void Step(SimWorld world)
    {
        WalkerSystem walkers = world.System<WalkerSystem>();
        int centre = walkers.MapSize / 2;
        for (int i = 0; i < walkers.Count; i++)
        {
            (int x, int z) = walkers.Position(i);
            int distance = Math.Abs(x - centre) + Math.Abs(z - centre);
            int chancePermille = Math.Max(1, 20 - distance / 4);
            if (_random.Chance(chancePermille, 1000))
            {
                TotalGrains += _random.NextInt(1, 50);
            }
        }
    }

    public void AppendHash(StateHasher hasher)
    {
        hasher.Add(TotalGrains);
    }
}
