namespace MineBoss.Sim;

/// <summary>
/// One independent random stream per system, derived from the world seed and the stream's name (ARC-03).
/// Giving each system its own stream means adding a draw in one system (say, weather) doesn't shift
/// the numbers another system (say, gold deposition) sees, so balance changes stay local.
/// </summary>
public sealed class RandomStreams
{
    // Ordinal-sorted so hashing and (later) saving visit streams in a fixed order.
    private readonly SortedDictionary<string, SimRandom> _streams = new(StringComparer.Ordinal);

    public RandomStreams(ulong worldSeed)
    {
        WorldSeed = worldSeed;
    }

    public ulong WorldSeed { get; }

    public IEnumerable<string> Names => _streams.Keys;

    /// <summary>Returns the stream for this name, creating it on first use. The same name always gets the same instance.</summary>
    public SimRandom Get(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            throw new ArgumentException("Stream name must not be empty.", nameof(name));
        }

        if (!_streams.TryGetValue(name, out SimRandom? stream))
        {
            ulong nameHash = StateHasher.HashName(name);
            // Mixing both seed and name into the start state and the name into the PCG sequence
            // keeps streams apart even for neighbouring world seeds.
            stream = new SimRandom(SplitMix64(WorldSeed ^ nameHash), SplitMix64(nameHash));
            _streams.Add(name, stream);
        }

        return stream;
    }

    internal void AppendHash(StateHasher hasher)
    {
        hasher.Add(WorldSeed);
        hasher.Add(_streams.Count);
        foreach (KeyValuePair<string, SimRandom> pair in _streams)
        {
            hasher.Add(pair.Key);
            pair.Value.AppendHash(hasher);
        }
    }

    internal void WriteState(SaveWriter writer)
    {
        writer.Write(_streams.Count);
        foreach (KeyValuePair<string, SimRandom> pair in _streams)
        {
            writer.Write(pair.Key);
            RandomState state = pair.Value.State;
            writer.Write(state.State);
            writer.Write(state.Increment);
        }
    }

    /// <summary>
    /// Restores every saved stream. Streams are restored in place (created if the save has one this world
    /// hasn't asked for yet), because systems keep references to their streams from construction.
    /// </summary>
    internal void ReadState(SaveReader reader)
    {
        int count = reader.ReadCount();
        for (int i = 0; i < count; i++)
        {
            string name = reader.ReadString();
            var state = new RandomState(reader.ReadULong(), reader.ReadULong());
            if (string.IsNullOrEmpty(name))
            {
                throw SaveReader.Corrupt("random stream with no name");
            }

            Get(name).Restore(state);
        }

        if (_streams.Count != count)
        {
            string missing = string.Join(", ", _streams.Keys);
            throw new SaveLoadException($"The save's random streams don't match this version of the game (this version has: {missing}).");
        }
    }

    private static ulong SplitMix64(ulong x)
    {
        unchecked
        {
            x += 0x9E3779B97F4A7C15UL;
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            return x ^ (x >> 31);
        }
    }
}
