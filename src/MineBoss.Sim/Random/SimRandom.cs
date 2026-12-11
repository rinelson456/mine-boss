namespace MineBoss.Sim;

/// <summary>
/// PCG32 (O'Neill, pcg-random.org, "pcg32" / XSH-RR 64/32). We use our own generator instead of
/// System.Random because the latter's algorithm is not guaranteed across .NET versions, and a
/// changed sequence would silently change every seeded game (ARC-03).
/// Integer-only by design: sim code must not draw floats, which can drift between platforms.
/// </summary>
public sealed class SimRandom
{
    private const ulong Multiplier = 6364136223846793005UL;

    private ulong _state;
    private ulong _increment;

    /// <summary>Seeds exactly like the reference pcg32_srandom_r(initState, initSequence).</summary>
    public SimRandom(ulong initState, ulong initSequence)
    {
        _state = 0;
        _increment = (initSequence << 1) | 1UL;
        NextUInt();
        _state = unchecked(_state + initState);
        NextUInt();
    }

    private SimRandom(RandomState state)
    {
        if ((state.Increment & 1UL) == 0)
        {
            throw new ArgumentException("PCG increment must be odd.", nameof(state));
        }

        _state = state.State;
        _increment = state.Increment;
    }

    /// <summary>The full generator state, as plain integers so saves (ARC-07) can store it.</summary>
    public RandomState State => new(_state, _increment);

    public static SimRandom FromState(RandomState state) => new(state);

    /// <summary>Puts this instance into a saved state, so systems holding a reference to it keep working after a load.</summary>
    internal void Restore(RandomState state)
    {
        if ((state.Increment & 1UL) == 0)
        {
            throw SaveReader.Corrupt("random stream with an even PCG increment");
        }

        _state = state.State;
        _increment = state.Increment;
    }

    public uint NextUInt()
    {
        ulong old = _state;
        _state = unchecked(old * Multiplier + _increment);
        uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
        int rotation = (int)(old >> 59);
        return (xorShifted >> rotation) | (xorShifted << (-rotation & 31));
    }

    /// <summary>
    /// Uniform in [0, bound). Lemire's multiply-and-reject method: no modulo bias,
    /// and the number of draws depends only on the generator state, so it stays deterministic.
    /// </summary>
    public uint NextUInt(uint bound)
    {
        if (bound == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bound), "Bound must be positive.");
        }

        ulong product = (ulong)NextUInt() * bound;
        uint low = (uint)product;
        if (low < bound)
        {
            uint threshold = unchecked(0u - bound) % bound;
            while (low < threshold)
            {
                product = (ulong)NextUInt() * bound;
                low = (uint)product;
            }
        }

        return (uint)(product >> 32);
    }

    /// <summary>Uniform in [0, maxExclusive).</summary>
    public int NextInt(int maxExclusive)
    {
        if (maxExclusive <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Must be positive.");
        }

        return (int)NextUInt((uint)maxExclusive);
    }

    /// <summary>Uniform in [minInclusive, maxExclusive).</summary>
    public int NextInt(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
        {
            throw new ArgumentOutOfRangeException(nameof(maxExclusive), "Range is empty.");
        }

        uint span = unchecked((uint)(maxExclusive - minInclusive));
        return unchecked(minInclusive + (int)NextUInt(span));
    }

    /// <summary>True with probability numerator / denominator, using integers only.</summary>
    public bool Chance(int numerator, int denominator)
    {
        if (denominator <= 0 || numerator < 0 || numerator > denominator)
        {
            throw new ArgumentOutOfRangeException(nameof(numerator), "Need 0 <= numerator <= denominator, denominator > 0.");
        }

        return NextInt(denominator) < numerator;
    }

    internal void AppendHash(StateHasher hasher)
    {
        hasher.Add(_state);
        hasher.Add(_increment);
    }
}

/// <summary>Serializable PCG32 state.</summary>
public readonly record struct RandomState(ulong State, ulong Increment);
