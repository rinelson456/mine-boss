namespace MineBoss.Sim;

/// <summary>
/// An entity is just an integer id (ARC-05). Ids start at 1 and are never reused, so a stale id
/// held by a job or a command can't silently point at a newer entity.
/// </summary>
public readonly record struct EntityId(int Value) : IComparable<EntityId>
{
    /// <summary>Never a live entity.</summary>
    public static EntityId None => default;

    public int CompareTo(EntityId other) => Value.CompareTo(other.Value);

    public override string ToString() => $"#{Value}";
}
