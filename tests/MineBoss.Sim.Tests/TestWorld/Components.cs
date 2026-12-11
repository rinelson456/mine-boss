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

    public readonly void Write(SaveWriter writer)
    {
        writer.Write(X);
        writer.Write(Z);
    }

    public void Read(SaveReader reader)
    {
        X = reader.ReadInt();
        Z = reader.ReadInt();
    }
}

public struct WalkTarget : IComponent
{
    public int X;
    public int Z;

    public WalkTarget(int x, int z)
    {
        X = x;
        Z = z;
    }

    public readonly void AppendHash(StateHasher hasher)
    {
        hasher.Add(X);
        hasher.Add(Z);
    }

    public readonly void Write(SaveWriter writer)
    {
        writer.Write(X);
        writer.Write(Z);
    }

    public void Read(SaveReader reader)
    {
        X = reader.ReadInt();
        Z = reader.ReadInt();
    }
}

public struct GoldPouch : IComponent
{
    public long Grains;

    public readonly void AppendHash(StateHasher hasher) => hasher.Add(Grains);

    public readonly void Write(SaveWriter writer) => writer.Write(Grains);

    public void Read(SaveReader reader) => Grains = reader.ReadLong();
}
