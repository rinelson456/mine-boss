using MineBoss.Sim;

namespace MineBoss.Sim.Tests.TestWorld;

public struct Position : IComponent
{
    public int X;
    public int Z;

    public Position(int x, int z)
    {
        X = x;
        Z = z;
    }

    public readonly void AppendHash(StateHasher hasher)
    {
        hasher.Add(X);
        hasher.Add(Z);
    }
}

public readonly record struct WalkTarget(int X, int Z) : IComponent
{
    public void AppendHash(StateHasher hasher)
    {
        hasher.Add(X);
        hasher.Add(Z);
    }
}

public struct GoldPouch : IComponent
{
    public long Grains;

    public readonly void AppendHash(StateHasher hasher) => hasher.Add(Grains);
}
