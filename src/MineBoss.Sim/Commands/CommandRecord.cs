namespace MineBoss.Sim;

/// <summary>A command as it was applied: when, in what order, and with what result.
/// The log of these is what deterministic replays (DEV-04) will be built on.</summary>
public sealed record CommandRecord(long Tick, long Sequence, ISimCommand Command, CommandResult Result);
