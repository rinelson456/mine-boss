namespace MineBoss.Sim;

/// <summary>
/// Work still to do at one cell: dig down <see cref="RemainingCm"/> more. Effort comes from the
/// <see cref="Source"/> entity, never from DigSystem itself, so in milestone 3 a worker can become the
/// source without DigSystem changing.
/// </summary>
public struct DigOrder : IComponent
{
    public int X;
    public int Z;
    public int RemainingCm;

    /// <summary>Effort paid but not yet enough for the next whole cm. Carried so no effort is lost to rounding.</summary>
    public int EffortCarry;

    public EntityId Source;

    public readonly void AppendHash(StateHasher hasher)
    {
        hasher.Add(X);
        hasher.Add(Z);
        hasher.Add(RemainingCm);
        hasher.Add(EffortCarry);
        hasher.Add(Source.Value);
    }

    public readonly void Write(SaveWriter writer)
    {
        writer.Write(X);
        writer.Write(Z);
        writer.Write(RemainingCm);
        writer.Write(EffortCarry);
        writer.Write(Source.Value);
    }

    public void Read(SaveReader reader)
    {
        X = reader.ReadInt();
        Z = reader.ReadInt();
        RemainingCm = reader.ReadInt();
        EffortCarry = reader.ReadInt();
        Source = new EntityId(reader.ReadInt());
    }
}

/// <summary>
/// Something that supplies digging effort each tick. For now the debug auto-digger has a fixed rate from
/// terrain.json; later a worker system will set this from tool, skill and whether the worker is on site.
/// Effort is spent on the source's orders in ascending order id: a source works one cell after another.
/// </summary>
public struct DigEffortSource : IComponent
{
    public int EffortPerTick;

    public readonly void AppendHash(StateHasher hasher) => hasher.Add(EffortPerTick);

    public readonly void Write(SaveWriter writer) => writer.Write(EffortPerTick);

    public void Read(SaveReader reader) => EffortPerTick = reader.ReadInt();
}
