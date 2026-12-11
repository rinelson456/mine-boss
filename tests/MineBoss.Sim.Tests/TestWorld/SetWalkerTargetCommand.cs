using MineBoss.Sim;

namespace MineBoss.Sim.Tests.TestWorld;

/// <summary>Test-only command: send a walker towards a cell. Rejected for unknown walkers or off-map cells.</summary>
public sealed record SetWalkerTargetCommand(int Walker, int X, int Z) : ISimCommand
{
    public CommandResult Apply(SimWorld world)
    {
        return world.System<WalkerSystem>().SetTarget(Walker, X, Z)
            ? CommandResult.Ok
            : CommandResult.Rejected($"Walker {Walker} can't target ({X}, {Z}).");
    }
}
