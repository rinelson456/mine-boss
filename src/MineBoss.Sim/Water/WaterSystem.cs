namespace MineBoss.Sim;

/// <summary>
/// Virtual-pipes shallow water on the terrain (WAT-01). Each cell has a depth and a flow in each of four
/// pipes to its neighbours. Flow builds with the difference in water-surface height and is scaled so no
/// cell gives away more than it holds. Everything is integer mm and the same integers leave one cell and
/// arrive in the next, so water is conserved exactly apart from the source and the drain.
/// </summary>
public sealed class WaterSystem : ISimSystem, IReadOnlyWater
{
    // Pipe directions: +x, -x, +z, -z.
    private static readonly int[] Dx = { 1, -1, 0, 0 };
    private static readonly int[] Dz = { 0, 0, 1, -1 };
    private const int Pipes = 4;
    private const int DrainPipe = 0; // +x, off the downstream edge

    private readonly TerrainSystem _terrain;
    private readonly WaterSettings _settings;
    private readonly int _width;
    private readonly int _depth;
    private readonly int[] _depthMm;
    private readonly int[] _flowMm; // [cell * Pipes + pipe], always >= 0
    private readonly int[] _headMm; // scratch: ground + water surface for this step
    private int[] _sourceCells;
    private long _addedMm;
    private long _drainedMm;

    // Ground height per cell in mm. Derived from the terrain, so left out of the hash; refreshed only for
    // cells the terrain reports as changed, because re-reading every column every step was a hot spot.
    private readonly int[] _groundMm;

    public WaterSystem(TerrainSystem terrain, WaterSettings settings, IReadOnlyList<int> sourceCells)
    {
        _terrain = terrain;
        _settings = settings;
        _width = terrain.Width;
        _depth = terrain.Depth;
        int cells = _width * _depth;
        _depthMm = new int[cells];
        _flowMm = new int[cells * Pipes];
        _headMm = new int[cells];
        _groundMm = new int[cells];
        _sourceCells = sourceCells.ToArray();
        RefreshAllGround();
    }

    public string Name => "Water";

    public IReadOnlyList<int> SourceCells => _sourceCells;

    public long AddedMm => _addedMm;

    public long DrainedMm => _drainedMm;

    public long TotalMm
    {
        get
        {
            long total = 0;
            foreach (int depth in _depthMm)
            {
                total += depth;
            }

            return total;
        }
    }

    public int DepthMm(int x, int z) => _depthMm[z * _width + x];

    public int FlowMm(int x, int z, WaterPipe pipe)
    {
        if ((uint)pipe >= Pipes)
        {
            throw new ArgumentOutOfRangeException(nameof(pipe));
        }

        return _flowMm[(z * _width + x) * Pipes + (int)pipe];
    }

    /// <summary>Runs after digging, so a cell dug this tick already changes flow this tick.</summary>
    public void Step(SimWorld world)
    {
        foreach (int cell in _terrain.ChangedCells)
        {
            _groundMm[cell] = _terrain.SurfaceHeightCm(cell % _width, cell / _width) * 10;
        }

        StepOnce();
    }

    /// <summary>True if the ground cache matches the terrain everywhere. For tests: a stale cache means water over ground that's gone.</summary>
    public bool GroundMatchesTerrain()
    {
        for (int z = 0; z < _depth; z++)
        {
            for (int x = 0; x < _width; x++)
            {
                if (_groundMm[z * _width + x] != _terrain.SurfaceHeightCm(x, z) * 10)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Runs steps outside the tick loop, at world creation, so the creek starts out flowing.</summary>
    internal void WarmUp(int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            StepOnce();
        }
    }

    private void StepOnce()
    {
        int inflow = _settings.SourceInflowMmPerStep;
        foreach (int cell in _sourceCells)
        {
            _depthMm[cell] += inflow;
        }

        _addedMm += (long)inflow * _sourceCells.Length;

        for (int cell = 0; cell < _headMm.Length; cell++)
        {
            _headMm[cell] = _groundMm[cell] + _depthMm[cell];
        }

        int damping = _settings.DampingPermille;
        int gain = _settings.GainPermille;

        // Pass 1: new pipe flows from the current state only, so cell order can't matter.
        for (int z = 0; z < _depth; z++)
        {
            for (int x = 0; x < _width; x++)
            {
                int cell = z * _width + x;
                long outflow = 0;
                for (int p = 0; p < Pipes; p++)
                {
                    int nx = x + Dx[p];
                    int nz = z + Dz[p];
                    int neighbourHead;
                    if (nx >= 0 && nz >= 0 && nx < _width && nz < _depth)
                    {
                        neighbourHead = _headMm[nz * _width + nx];
                    }
                    else if (p == DrainPipe)
                    {
                        neighbourHead = _groundMm[cell]; // ground runs on level past the edge; water runs off
                    }
                    else
                    {
                        _flowMm[cell * Pipes + p] = 0; // the other map edges are walls
                        continue;
                    }

                    int flow = _flowMm[cell * Pipes + p] * damping / 1000
                        + (_headMm[cell] - neighbourHead) * gain / 1000;
                    if (flow < 0)
                    {
                        flow = 0;
                    }

                    _flowMm[cell * Pipes + p] = flow;
                    outflow += flow;
                }

                int available = _depthMm[cell];
                if (outflow > available)
                {
                    for (int p = 0; p < Pipes; p++)
                    {
                        _flowMm[cell * Pipes + p] = (int)(_flowMm[cell * Pipes + p] * (long)available / outflow);
                    }
                }
            }
        }

        // Pass 2: move water. Integer adds commute, so the result is order-independent, and each cell's
        // outflow is capped at its depth, so no depth goes negative.
        for (int z = 0; z < _depth; z++)
        {
            for (int x = 0; x < _width; x++)
            {
                int cell = z * _width + x;
                for (int p = 0; p < Pipes; p++)
                {
                    int flow = _flowMm[cell * Pipes + p];
                    if (flow == 0)
                    {
                        continue;
                    }

                    _depthMm[cell] -= flow;
                    int nx = x + Dx[p];
                    int nz = z + Dz[p];
                    if (nx >= 0 && nz >= 0 && nx < _width && nz < _depth)
                    {
                        _depthMm[nz * _width + nx] += flow;
                    }
                    else
                    {
                        _drainedMm += flow;
                    }
                }
            }
        }
    }

    public void AppendHash(StateHasher hasher)
    {
        hasher.AddAll(_depthMm);
        hasher.AddAll(_flowMm);
        hasher.Add(_addedMm);
        hasher.Add(_drainedMm);
    }

    public void WriteState(SaveWriter writer)
    {
        writer.Write(_depthMm);
        writer.Write(_flowMm);
        writer.Write(_addedMm);
        writer.Write(_drainedMm);
        writer.Write(_sourceCells);
    }

    /// <summary>Loads depths and flows, then rebuilds the ground cache from the terrain, which loads first.</summary>
    public void ReadState(SaveReader reader)
    {
        reader.ReadInto(_depthMm, "water depths");
        reader.ReadInto(_flowMm, "pipe flows");
        _addedMm = reader.ReadLong();
        _drainedMm = reader.ReadLong();
        int[] sources = reader.ReadIntArray();
        foreach (int cell in sources)
        {
            if (cell < 0 || cell >= _depthMm.Length)
            {
                throw SaveReader.Corrupt($"water source cell {cell} is off the map");
            }
        }

        foreach (int value in _depthMm)
        {
            if (value < 0)
            {
                throw SaveReader.Corrupt("negative water depth");
            }
        }

        _sourceCells = sources;
        RefreshAllGround();
    }

    private void RefreshAllGround()
    {
        for (int z = 0; z < _depth; z++)
        {
            for (int x = 0; x < _width; x++)
            {
                _groundMm[z * _width + x] = _terrain.SurfaceHeightCm(x, z) * 10;
            }
        }
    }
}
