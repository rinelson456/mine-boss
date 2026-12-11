using MineBoss.Sim;

namespace MineBoss.Sim.Tests.TestWorld;

/// <summary>Records what happened when, for ordering tests. Not hashed beyond its step count.</summary>
public sealed class ProbeSystem : ISimSystem
{
    private readonly List<string> _events;

    public ProbeSystem(string name, List<string> events)
    {
        Name = name;
        _events = events;
    }

    public string Name { get; }

    public int Value { get; set; }

    /// <summary>Optional hook run during Step, e.g. to enqueue a command mid-tick.</summary>
    public Action<SimWorld>? OnStep { get; set; }

    public void Step(SimWorld world)
    {
        _events.Add($"{Name}@{world.Tick} value={Value}");
        OnStep?.Invoke(world);
    }

    public void AppendHash(StateHasher hasher)
    {
        hasher.Add(Value);
    }

    public void WriteState(SaveWriter writer) => writer.Write(Value);

    public void ReadState(SaveReader reader) => Value = reader.ReadInt();
}

/// <summary>Sets a probe's value and logs that it ran. Rejects negative values.</summary>
public sealed record SetProbeCommand(string Probe, int Value, List<string> Events) : ISimCommand
{
    public CommandResult Apply(SimWorld world)
    {
        if (Value < 0)
        {
            Events.Add($"reject {Probe}={Value}@{world.Tick}");
            return CommandResult.Rejected("Negative value.");
        }

        foreach (ISimSystem system in world.Systems)
        {
            if (system is ProbeSystem probe && probe.Name == Probe)
            {
                probe.Value = Value;
                Events.Add($"set {Probe}={Value}@{world.Tick}");
                return CommandResult.Ok;
            }
        }

        return CommandResult.Rejected("No such probe.");
    }
}
