namespace MineBoss.Sim;

/// <summary>
/// How each command type is written into saves, under a stable name (ARC-07). Pending commands are saved
/// so a save made between a click and the next tick doesn't lose the click. Names, not CLR type names,
/// go in the file, so renaming a class can't break old saves.
/// </summary>
public sealed class CommandCodecs
{
    // Lookup only, never iterated, so Dictionary order can't reach the save bytes.
    private readonly Dictionary<Type, (string Name, Action<ISimCommand, SaveWriter> Write)> _byType = new();
    private readonly Dictionary<string, Func<SaveReader, ISimCommand>> _byName = new(StringComparer.Ordinal);

    public CommandCodecs Register<T>(string name, Action<T, SaveWriter> write, Func<SaveReader, T> read)
        where T : class, ISimCommand
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (_byName.ContainsKey(name) || _byType.ContainsKey(typeof(T)))
        {
            throw new ArgumentException($"Command '{name}' ({typeof(T).Name}) is already registered.", nameof(name));
        }

        _byType.Add(typeof(T), (name, (command, writer) => write((T)command, writer)));
        _byName.Add(name, reader => read(reader));
        return this;
    }

    internal void Write(ISimCommand command, SaveWriter writer)
    {
        if (!_byType.TryGetValue(command.GetType(), out (string Name, Action<ISimCommand, SaveWriter> Write) codec))
        {
            // A programming error, not a player-facing one: every command type the game enqueues must be registered.
            throw new InvalidOperationException($"{command.GetType().Name} has no save codec; register it in CommandCodecs.");
        }

        writer.Write(codec.Name);
        codec.Write(command, writer);
    }

    internal ISimCommand Read(SaveReader reader)
    {
        string name = reader.ReadString();
        if (!_byName.TryGetValue(name, out Func<SaveReader, ISimCommand>? read))
        {
            throw new SaveLoadException($"The save has a pending '{name}' command that this version of the game doesn't know.");
        }

        return read(reader);
    }
}
