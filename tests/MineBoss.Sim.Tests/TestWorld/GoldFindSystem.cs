using MineBoss.Sim;

namespace MineBoss.Sim.Tests.TestWorld;

/// <summary>
/// Test-only: each tick, each walker with a pouch has a small chance of finding gold, more near the
/// map centre. Joins two component stores and uses its own random stream, like real systems will.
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

    public void Step(SimWorld world)
    {
        int centre = world.System<WalkerSystem>().MapSize / 2;
        foreach (EntityId walker in world.Entities.With<Position, GoldPouch>())
        {
            Position position = world.Entities.Get<Position>(walker);
            int distance = Math.Abs(position.X - centre) + Math.Abs(position.Z - centre);
            int chancePermille = Math.Max(1, 20 - distance / 4);
            if (_random.Chance(chancePermille, 1000))
            {
                world.Entities.Get<GoldPouch>(walker).Grains += _random.NextInt(1, 50);
            }
        }
    }

    public void AppendHash(StateHasher hasher)
    {
    }

    public void WriteState(SaveWriter writer)
    {
    }

    public void ReadState(SaveReader reader)
    {
    }

    public static long TotalGrains(SimWorld world)
    {
        long total = 0;
        foreach (EntityId walker in world.Entities.Store<GoldPouch>())
        {
            total += world.Entities.Get<GoldPouch>(walker).Grains;
        }

        return total;
    }
}
