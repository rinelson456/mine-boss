namespace MineBoss.Sim;

/// <summary>
/// Works dig orders each tick (TER-02). Each source's effort for the tick is spent on its orders in
/// ascending order id. An order that finishes passes its unspent effort on to the source's next order;
/// one that runs short keeps the remainder as carry. Finished orders (target depth or bedrock) are destroyed.
/// </summary>
public sealed class DigSystem : ISimSystem
{
    // Scratch, reused every tick. Lookup only (never iterated), so Dictionary order can't leak into results.
    private readonly Dictionary<int, int> _effortLeft = new();
    private readonly List<EntityId> _finished = new();

    public string Name => "Digging";

    public void Step(SimWorld world)
    {
        TerrainSystem terrain = world.System<TerrainSystem>();
        ComponentStore<DigOrder> orders = world.Entities.Store<DigOrder>();
        ComponentStore<DigEffortSource> sources = world.Entities.Store<DigEffortSource>();
        _effortLeft.Clear();
        _finished.Clear();

        foreach (EntityId id in orders)
        {
            ref DigOrder order = ref orders.Get(id);
            if (!sources.TryGet(order.Source, out DigEffortSource source))
            {
                continue; // no effort supplier: the order waits
            }

            if (!_effortLeft.TryGetValue(order.Source.Value, out int pool))
            {
                pool = source.EffortPerTick;
            }

            int effort = pool + order.EffortCarry;
            order.RemainingCm -= terrain.Dig(order.X, order.Z, order.RemainingCm, ref effort);

            if (order.RemainingCm == 0 || terrain.AtBedrock(order.X, order.Z))
            {
                _effortLeft[order.Source.Value] = effort;
                _finished.Add(id);
            }
            else
            {
                // Ran short: what's left can't buy a whole cm of this layer, so keep it for next tick.
                order.EffortCarry = effort;
                _effortLeft[order.Source.Value] = 0;
            }
        }

        foreach (EntityId id in _finished)
        {
            world.Entities.Destroy(id);
        }
    }

    // State lives in DigOrder and DigEffortSource components; the dictionary and list are per-tick scratch.
    public void AppendHash(StateHasher hasher)
    {
    }

    public void WriteState(SaveWriter writer)
    {
    }

    public void ReadState(SaveReader reader)
    {
    }
}
