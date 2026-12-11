namespace MineBoss.Sim;

/// <summary>
/// One simulation system (terrain, water, jobs...). Systems run once per tick in the order they were
/// added, which is part of the deterministic contract: reordering them changes results.
/// </summary>
public interface ISimSystem
{
    /// <summary>Stable name, used in the state hash and as the usual random stream name.</summary>
    string Name { get; }

    void Step(SimWorld world);

    /// <summary>Adds every piece of this system's state to the hash, in a fixed order.</summary>
    void AppendHash(StateHasher hasher);

    /// <summary>
    /// Writes everything <see cref="AppendHash"/> covers (ARC-07). Derived values and scratch can be left out
    /// if <see cref="ReadState"/> rebuilds them. Bump the save-format version when this changes.
    /// </summary>
    void WriteState(SaveWriter writer);

    /// <summary>
    /// Replaces this system's state with what <see cref="WriteState"/> wrote. Runs in system order, after
    /// entities and the systems before this one have loaded.
    /// </summary>
    void ReadState(SaveReader reader);
}
