using MineBoss.Sim;

namespace MineBoss.Sim.Tests.TestWorld;

/// <summary>Test-only command: send a walker towards a cell. Rejected for unknown walkers or off-map cells.</summary>
public sealed record SetWalkerTargetCommand(EntityId Walker, int X, int Z) : ISimCommand
{
    public CommandResult Apply(SimWorld world)
    {
        if (!world.Entities.Exists(Walker) || !world.Entities.Has<Position>(Walker))
        {
            return CommandResult.Rejected($"{Walker} is not a walker.");
        }

        if (!world.System<WalkerSystem>().OnMap(X, Z))
        {
            return CommandResult.Rejected($"({X}, {Z}) is off the map.");
        }

        world.Entities.Remove<WalkTarget>(Walker);
        world.Entities.Add(Walker, new WalkTarget(X, Z));
        return CommandResult.Ok;
    }

    public static void Write(SetWalkerTargetCommand command, SaveWriter writer)
    {
        writer.Write(command.Walker.Value);
        writer.Write(command.X);
        writer.Write(command.Z);
    }

    public static SetWalkerTargetCommand Read(SaveReader reader) =>
        new(new EntityId(reader.ReadInt()), reader.ReadInt(), reader.ReadInt());
}

/// <summary>Test-only command: a new walker arrives at a cell. Exercises entity creation mid-game.</summary>
public sealed record HireWalkerCommand(int X, int Z) : ISimCommand
{
    public CommandResult Apply(SimWorld world)
    {
        if (!world.System<WalkerSystem>().OnMap(X, Z))
        {
            return CommandResult.Rejected($"({X}, {Z}) is off the map.");
        }

        EntityId walker = world.Entities.Create();
        world.Entities.Add(walker, new Position(X, Z));
        world.Entities.Add(walker, new GoldPouch());
        return CommandResult.Ok;
    }

    public static void Write(HireWalkerCommand command, SaveWriter writer)
    {
        writer.Write(command.X);
        writer.Write(command.Z);
    }

    public static HireWalkerCommand Read(SaveReader reader) => new(reader.ReadInt(), reader.ReadInt());
}

/// <summary>Test-only command: a walker leaves. Exercises entity destruction mid-game.</summary>
public sealed record DismissWalkerCommand(EntityId Walker) : ISimCommand
{
    public CommandResult Apply(SimWorld world)
    {
        if (!world.Entities.Exists(Walker))
        {
            return CommandResult.Rejected($"{Walker} does not exist.");
        }

        world.Entities.Destroy(Walker);
        return CommandResult.Ok;
    }

    public static void Write(DismissWalkerCommand command, SaveWriter writer) => writer.Write(command.Walker.Value);

    public static DismissWalkerCommand Read(SaveReader reader) => new(new EntityId(reader.ReadInt()));
}
