using MineBoss.Sim;

namespace MineBoss.Sim.Tests.TestWorld;

public static class StoreExtensions
{
    /// <summary>Snapshot of a store's ids in iteration order (the store's own enumerator doesn't allocate, so it isn't IEnumerable).</summary>
    public static List<EntityId> Ids<T>(this ComponentStore<T> store) where T : struct, IComponent
    {
        var ids = new List<EntityId>();
        foreach (EntityId id in store)
        {
            ids.Add(id);
        }

        return ids;
    }
}
