namespace MineBoss.Sim;

/// <summary>
/// Orders digging: every cell within <see cref="RadiusCells"/> of (X, Z) is to be dug <see cref="DepthCm"/>
/// deeper, with effort from <see cref="Source"/>. Repeating the command on a cell with an open order
/// from the same source deepens that order instead of adding a second one.
/// </summary>
public sealed record DigCommand(int X, int Z, int RadiusCells, int DepthCm, EntityId Source) : ISimCommand
{
    public const int MaxRadiusCells = 16;
    public const int MaxDepthCm = 10_000;

    public CommandResult Apply(SimWorld world)
    {
        TerrainSystem terrain = world.System<TerrainSystem>();
        EntityRegistry entities = world.Entities;
        if (RadiusCells < 0 || RadiusCells > MaxRadiusCells)
        {
            return CommandResult.Rejected($"Radius {RadiusCells} must be 0..{MaxRadiusCells}.");
        }

        if (DepthCm <= 0 || DepthCm > MaxDepthCm)
        {
            return CommandResult.Rejected($"Depth {DepthCm} cm must be 1..{MaxDepthCm}.");
        }

        if (!terrain.InBounds(X, Z))
        {
            return CommandResult.Rejected($"({X}, {Z}) is off the map.");
        }

        if (!entities.Exists(Source) || !entities.Has<DigEffortSource>(Source))
        {
            return CommandResult.Rejected($"{Source} can't supply digging effort.");
        }

        ComponentStore<DigOrder> orders = entities.Store<DigOrder>();
        int ordered = 0;
        int r2 = RadiusCells * RadiusCells;
        for (int dz = -RadiusCells; dz <= RadiusCells; dz++)
        {
            for (int dx = -RadiusCells; dx <= RadiusCells; dx++)
            {
                int x = X + dx;
                int z = Z + dz;
                if (dx * dx + dz * dz > r2 || !terrain.InBounds(x, z) || terrain.AtBedrock(x, z))
                {
                    continue;
                }

                if (!TryDeepenExisting(orders, x, z))
                {
                    EntityId order = entities.Create();
                    entities.Add(order, new DigOrder { X = x, Z = z, RemainingCm = DepthCm, Source = Source });
                }

                ordered++;
            }
        }

        return ordered > 0 ? CommandResult.Ok : CommandResult.Rejected("Nothing to dig: every cell is at bedrock.");
    }

    /// <summary>Save codec (ARC-07): pending dig commands survive a save made before the next tick.</summary>
    public static void Write(DigCommand command, SaveWriter writer)
    {
        writer.Write(command.X);
        writer.Write(command.Z);
        writer.Write(command.RadiusCells);
        writer.Write(command.DepthCm);
        writer.Write(command.Source.Value);
    }

    public static DigCommand Read(SaveReader reader) =>
        new(reader.ReadInt(), reader.ReadInt(), reader.ReadInt(), reader.ReadInt(), new EntityId(reader.ReadInt()));

    // Linear scan: open orders are few. Revisit with a cell index if designations grow large.
    private bool TryDeepenExisting(ComponentStore<DigOrder> orders, int x, int z)
    {
        foreach (EntityId id in orders)
        {
            ref DigOrder order = ref orders.Get(id);
            if (order.X == x && order.Z == z && order.Source == Source)
            {
                order.RemainingCm = Math.Min(order.RemainingCm + DepthCm, MaxDepthCm);
                return true;
            }
        }

        return false;
    }
}
