namespace MineBoss.Sim;

/// <summary>
/// Everything the simulation owns: the tick counter, the random streams, the entities and the systems,
/// plus the read-only content they were built from.
/// Commands and systems receive this; the view only gets read access through the systems' own read-only views.
/// </summary>
public sealed class SimWorld
{
    private readonly List<ISimSystem> _systems = new();

    internal SimWorld(ulong seed, GameContent content)
    {
        Random = new RandomStreams(seed);
        Content = content;
    }

    public ulong Seed => Random.WorldSeed;

    /// <summary>Number of completed ticks. While a tick runs, this is that tick's number (0-based).</summary>
    public long Tick { get; internal set; }

    public RandomStreams Random { get; }

    /// <summary>Content definitions (materials, layers...). Read-only: the same input as the seed.</summary>
    public GameContent Content { get; }

    public EntityRegistry Entities { get; } = new();

    public IReadOnlyList<ISimSystem> Systems => _systems;

    /// <summary>Finds the system of this type. Linear search: there are only a handful of systems.</summary>
    public T System<T>() where T : class, ISimSystem
    {
        foreach (ISimSystem system in _systems)
        {
            if (system is T match)
            {
                return match;
            }
        }

        throw new InvalidOperationException($"No system of type {typeof(T).Name} has been added.");
    }

    internal void AddSystem(ISimSystem system)
    {
        foreach (ISimSystem existing in _systems)
        {
            if (existing.Name == system.Name)
            {
                throw new ArgumentException($"A system named '{system.Name}' already exists.", nameof(system));
            }
        }

        _systems.Add(system);
    }
}
