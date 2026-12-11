namespace MineBoss.Sim;

/// <summary>
/// The fixed-tick simulation loop (ARC-02). Each Step is one tick: apply the commands due this tick,
/// then run every system in order. Nothing here reads the clock or the frame rate; how many ticks
/// run per frame is the host's business (see <see cref="TickClock"/>). Single-threaded by design.
/// </summary>
public sealed class Simulation
{
    /// <summary>Ticks per game-second at 1x speed.</summary>
    public const int TicksPerSecond = 10;

    private readonly CommandQueue _queue = new();
    private readonly List<CommandRecord> _log = new();
    private readonly List<ScheduledCommand> _due = new();
    private bool _stepping;

    public Simulation(ulong seed, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        World = new SimWorld(seed, content);
    }

    public SimWorld World { get; }

    public long Tick => World.Tick;

    public int PendingCommandCount => _queue.PendingCount;

    /// <summary>True while a tick runs. Saves are refused then: a half-run tick has no consistent state.</summary>
    public bool IsStepping => _stepping;

    internal CommandQueue Queue => _queue;

    /// <summary>
    /// Every command applied so far, in order. Grows for the whole session. Not saved: it isn't part of the
    /// state hash and past commands don't affect future ticks, so a loaded game starts with an empty log.
    /// Replays (DEV-04) will decide what to keep.
    /// </summary>
    public IReadOnlyList<CommandRecord> CommandLog => _log;

    /// <summary>Systems must all be added before the first tick, so every run has the same system list.</summary>
    public void AddSystem(ISimSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (_stepping || Tick > 0)
        {
            throw new InvalidOperationException("Systems must be added before the first tick.");
        }

        World.AddSystem(system);
    }

    /// <summary>
    /// Queues a command for the next tick to start. A command enqueued while a tick is running
    /// waits for the following tick, so a tick never sees half its inputs.
    /// Returns the command's sequence number.
    /// </summary>
    public long Enqueue(ISimCommand command)
    {
        long tick = _stepping ? Tick + 1 : Tick;
        return _queue.Enqueue(command, tick);
    }

    /// <summary>Advances the simulation by exactly one tick.</summary>
    public void Step()
    {
        if (_stepping)
        {
            throw new InvalidOperationException("Step is not re-entrant.");
        }

        _stepping = true;
        try
        {
            ApplyDueCommands();
            foreach (ISimSystem system in World.Systems)
            {
                system.Step(World);
            }

            World.Tick++;
        }
        finally
        {
            _stepping = false;
        }
    }

    /// <summary>
    /// Hash of the full simulation state: content, tick, random streams, entities and every system, in order.
    /// Content is included so runs on different content can't produce matching hashes.
    /// </summary>
    public ulong StateHash()
    {
        var hasher = new StateHasher();
        World.Content.AppendHash(hasher);
        hasher.Add(World.Tick);
        World.Random.AppendHash(hasher);
        World.Entities.AppendHash(hasher);
        hasher.Add(World.Systems.Count);
        foreach (ISimSystem system in World.Systems)
        {
            hasher.Add(system.Name);
            system.AppendHash(hasher);
        }

        return hasher.Value;
    }

    private void ApplyDueCommands()
    {
        _due.Clear();
        _queue.TakeDue(World.Tick, _due);
        foreach (ScheduledCommand scheduled in _due)
        {
            CommandResult result = scheduled.Command.Apply(World);
            _log.Add(new CommandRecord(World.Tick, scheduled.Sequence, scheduled.Command, result));
        }
    }
}
