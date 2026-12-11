namespace MineBoss.Sim;

/// <summary>
/// Smoothed 2D value noise in 0..1000. The lattice is drawn from a sim random stream in a fixed
/// row-major order, so terrain comes from the world seed through the sim's own RNG (ARC-03).
/// Integer-only: sampling never touches floats.
/// </summary>
internal sealed class ValueNoise
{
    private readonly int[] _lattice;
    private readonly int _columns;
    private readonly int _scale;

    public ValueNoise(SimRandom random, int width, int depth, int scaleCells)
    {
        _scale = scaleCells;
        _columns = width / scaleCells + 2;
        int rows = depth / scaleCells + 2;
        _lattice = new int[_columns * rows];
        for (int i = 0; i < _lattice.Length; i++)
        {
            _lattice[i] = random.NextInt(1001);
        }
    }

    /// <summary>Sample at a non-negative cell coordinate.</summary>
    public int Sample(int x, int z)
    {
        int ix = x / _scale;
        int iz = z / _scale;
        int sx = SmoothStep((x - ix * _scale) * 1000 / _scale);
        int sz = SmoothStep((z - iz * _scale) * 1000 / _scale);

        int a = _lattice[iz * _columns + ix];
        int b = _lattice[iz * _columns + ix + 1];
        int c = _lattice[(iz + 1) * _columns + ix];
        int d = _lattice[(iz + 1) * _columns + ix + 1];
        int near = a + (b - a) * sx / 1000;
        int far = c + (d - c) * sx / 1000;
        return near + (far - near) * sz / 1000;
    }

    // 3t^2 - 2t^3 on 0..1000, so lattice joins have no visible creases.
    private static int SmoothStep(int t) => (int)((long)t * t * (3000 - 2 * t) / 1_000_000);
}
