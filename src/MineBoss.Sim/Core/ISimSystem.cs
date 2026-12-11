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
}
