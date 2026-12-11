namespace MineBoss.Sim;

/// <summary>
/// Commands waiting for their tick, kept in (tick, sequence) order. The sequence number is the
/// tie-break for commands in the same tick: it records arrival order, so two players' (or one
/// player's two) actions in one tick always apply in the same order on replay (ARC-04).
/// </summary>
public sealed class CommandQueue
{
    private readonly List<ScheduledCommand> _pending = new();
    private long _nextSequence;

    public int PendingCount => _pending.Count;

    /// <summary>Schedules a command for the given tick and returns its sequence number.</summary>
    public long Enqueue(ISimCommand command, long tick)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (tick < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tick), "Tick must not be negative.");
        }

        var scheduled = new ScheduledCommand(tick, _nextSequence++, command);

        // Insert after every command with tick <= this one. Sequence numbers only grow,
        // so this keeps (tick, sequence) order without a full sort.
        int index = _pending.Count;
        while (index > 0 && _pending[index - 1].Tick > tick)
        {
            index--;
        }

        _pending.Insert(index, scheduled);
        return scheduled.Sequence;
    }

    /// <summary>Moves every command due at or before this tick into <paramref name="due"/>, in order.</summary>
    public void TakeDue(long tick, List<ScheduledCommand> due)
    {
        int count = 0;
        while (count < _pending.Count && _pending[count].Tick <= tick)
        {
            due.Add(_pending[count]);
            count++;
        }

        _pending.RemoveRange(0, count);
    }

    internal void WriteState(SaveWriter writer, CommandCodecs codecs)
    {
        writer.Write(_nextSequence);
        writer.Write(_pending.Count);
        foreach (ScheduledCommand scheduled in _pending)
        {
            writer.Write(scheduled.Tick);
            writer.Write(scheduled.Sequence);
            codecs.Write(scheduled.Command, writer);
        }
    }

    /// <summary>Replaces the queue with the saved one, keeping sequence numbers so later commands sort the same.</summary>
    internal void ReadState(SaveReader reader, CommandCodecs codecs, long currentTick)
    {
        long nextSequence = reader.ReadLong();
        int count = reader.ReadCount();
        var pending = new List<ScheduledCommand>(count);
        for (int i = 0; i < count; i++)
        {
            long tick = reader.ReadLong();
            long sequence = reader.ReadLong();
            ISimCommand command = codecs.Read(reader);
            ScheduledCommand? previous = pending.Count > 0 ? pending[^1] : null;
            bool ordered = previous is null
                || previous.Value.Tick < tick
                || (previous.Value.Tick == tick && previous.Value.Sequence < sequence);
            if (tick < currentTick || sequence < 0 || sequence >= nextSequence || !ordered)
            {
                throw SaveReader.Corrupt($"pending command {i} is out of order");
            }

            pending.Add(new ScheduledCommand(tick, sequence, command));
        }

        _pending.Clear();
        _pending.AddRange(pending);
        _nextSequence = nextSequence;
    }
}

public readonly record struct ScheduledCommand(long Tick, long Sequence, ISimCommand Command);
