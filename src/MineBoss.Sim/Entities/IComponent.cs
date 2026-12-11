namespace MineBoss.Sim;

/// <summary>
/// Component data (position, inventory, job, skills...). Components are structs so stores can hold
/// them in flat arrays and copies can't alias. Every field that is game state must be hashed.
/// </summary>
public interface IComponent
{
    void AppendHash(StateHasher hasher);
}

/// <summary>Type-erased view of a store, so the registry can destroy and hash without knowing T.</summary>
internal interface IComponentStore
{
    string Name { get; }

    bool Remove(EntityId entity);

    void AppendHash(StateHasher hasher);
}
