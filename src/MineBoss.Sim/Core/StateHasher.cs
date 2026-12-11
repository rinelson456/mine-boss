namespace MineBoss.Sim;

/// <summary>
/// FNV-1a (64-bit) over simulation state, used by determinism tests and, later, replays (DEV-04).
/// We hash explicit integer values in a fixed order rather than serialising objects, so the hash
/// can't depend on memory layout, dictionary order or culture settings.
/// </summary>
public sealed class StateHasher
{
    private const ulong OffsetBasis = 14695981039346656037UL;
    private const ulong Prime = 1099511628211UL;

    public ulong Value { get; private set; } = OffsetBasis;

    public void Add(byte value)
    {
        Value = unchecked((Value ^ value) * Prime);
    }

    public void Add(ulong value)
    {
        for (int i = 0; i < 8; i++)
        {
            Add((byte)(value >> (i * 8)));
        }
    }

    public void Add(long value) => Add(unchecked((ulong)value));

    public void Add(int value) => Add(unchecked((ulong)(uint)value));

    public void Add(uint value) => Add((ulong)value);

    public void Add(bool value) => Add(value ? (byte)1 : (byte)0);

    /// <summary>
    /// Hashes a length prefix and then every element. Large state (terrain, water) is hashed a whole word per
    /// step rather than byte by byte: about 8x faster, and each step is still a bijection of the running value,
    /// so changing any one element always changes the result.
    /// </summary>
    public void AddAll(ReadOnlySpan<int> values)
    {
        Add(values.Length);
        ulong value = Value;
        foreach (int element in values)
        {
            value = unchecked((value ^ (uint)element) * Prime);
        }

        Value = value;
    }

    public void AddAll(ReadOnlySpan<long> values)
    {
        Add(values.Length);
        ulong value = Value;
        foreach (long element in values)
        {
            value = unchecked((value ^ (ulong)element) * Prime);
        }

        Value = value;
    }

    /// <summary>Hashes raw bytes with no length prefix, byte by byte (FNV-1a proper). Used for save checksums.</summary>
    public void AddBytes(ReadOnlySpan<byte> bytes)
    {
        ulong value = Value;
        foreach (byte b in bytes)
        {
            value = unchecked((value ^ b) * Prime);
        }

        Value = value;
    }

    /// <summary>Hashes UTF-16 code units with a length prefix, so "ab"+"c" and "a"+"bc" differ.</summary>
    public void Add(string value)
    {
        Add(value.Length);
        foreach (char c in value)
        {
            Add((byte)c);
            Add((byte)(c >> 8));
        }
    }

    public override string ToString() => Value.ToString("X16");

    /// <summary>
    /// A stable 64-bit hash of a name. string.GetHashCode is randomised per process in .NET,
    /// so it must never be used for anything that feeds simulation state.
    /// </summary>
    public static ulong HashName(string name)
    {
        var hasher = new StateHasher();
        hasher.Add(name);
        return hasher.Value;
    }
}
