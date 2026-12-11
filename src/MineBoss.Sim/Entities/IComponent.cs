namespace MineBoss.Sim;

/// <summary>
/// Component data (position, inventory, job, skills...). Components are structs so stores can hold
/// them in flat arrays and copies can't alias. Every field that is game state must be hashed.
/// </summary>
public interface IComponent
{
    void AppendHash(StateHasher hasher);

    /// <summary>Writes every field <see cref="AppendHash"/> covers (ARC-07).</summary>
    void Write(SaveWriter writer);

    /// <summary>Fills this (default) value from what <see cref="Write"/> wrote.</summary>
    void Read(SaveReader reader);
}

/// <summary>Type-erased view of a store, so the registry can destroy and hash without knowing T.</summary>
internal interface IComponentStore
{
    string Name { get; }

    bool Remove(EntityId entity);

    void AppendHash(StateHasher hasher);

    void WriteState(SaveWriter writer);

    /// <summary>Replaces the store's contents. Every id must be alive, per <paramref name="isAlive"/>.</summary>
    void ReadState(SaveReader reader, Func<int, bool> isAlive);
}
