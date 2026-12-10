namespace GodotTerrain.Sim;

// FNV-1a over raw integer state. Used to prove two runs ended in the same place (ARC-03).
public sealed class StateHasher
{
    private ulong _hash = 14695981039346656037UL;

    public ulong Value => _hash;

    public void Add(long value)
    {
        for (int i = 0; i < 8; i++)
        {
            _hash ^= (byte)(value >> (i * 8));
            _hash *= 1099511628211UL;
        }
    }

    public void Add(int[] values)
    {
        Add(values.Length);
        foreach (int v in values) Add(v);
    }
}
