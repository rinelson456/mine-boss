namespace MineBoss.Sim;

/// <summary>
/// A player action (designate, build, hire, sell) entering the simulation (ARC-04). The view never
/// changes sim state itself; it enqueues a command and the sim applies it at the start of a tick.
/// Commands must be deterministic: everything they need is in their own fields or in the world.
/// </summary>
public interface ISimCommand
{
    /// <summary>Validates against the current world and either changes it or rejects without changing anything.</summary>
    CommandResult Apply(SimWorld world);
}

/// <summary>Outcome of applying a command. Rejection is normal (the claim is taken, no money), not an exception.</summary>
public readonly record struct CommandResult(bool Applied, string? RejectionReason)
{
    public static CommandResult Ok { get; } = new(true, null);

    public static CommandResult Rejected(string reason) => new(false, reason);
}
