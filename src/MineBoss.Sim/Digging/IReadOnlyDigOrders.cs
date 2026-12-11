namespace MineBoss.Sim;

/// <summary>One open dig order as the view sees it: a copy, so nothing can write back.</summary>
public readonly record struct DigOrderInfo(EntityId Id, int X, int Z, int RemainingCm);

/// <summary>
/// What the view may read of open dig orders (DEV-01 overlay). The component store itself hands out
/// writable references, so the view gets copies through this instead (CLAUDE.md rule 1).
/// </summary>
public interface IReadOnlyDigOrders
{
    int Count { get; }

    /// <summary>Replaces the contents of <paramref name="buffer"/> with every open order, in ascending id order.</summary>
    void CopyTo(List<DigOrderInfo> buffer);
}

internal sealed class DigOrderReader : IReadOnlyDigOrders
{
    private readonly ComponentStore<DigOrder> _orders;

    public DigOrderReader(ComponentStore<DigOrder> orders)
    {
        _orders = orders;
    }

    public int Count => _orders.Count;

    public void CopyTo(List<DigOrderInfo> buffer)
    {
        buffer.Clear();
        foreach (EntityId id in _orders)
        {
            DigOrder order = _orders.Get(id);
            buffer.Add(new DigOrderInfo(id, order.X, order.Z, order.RemainingCm));
        }
    }
}
