using System.Collections.Generic;

namespace GodotTerrain.Sim;

// Tune these by eye in the spike. All per-mille values are integers so tuning never
// introduces floating-point drift (ARC-03).
public static class WaterTuning
{
    // Share of last step's pipe flow that carries into this step, per mille. Momentum lets
    // water run down a channel instead of creeping; too high and pools slosh for a long time.
    public const int DampingPermille = 900;

    // Flow added per step for each mm of head difference, per mille. Pipe flow ignores depth,
    // so too low and the creek can only carry the inflow by piling up (at 120 it was over 1 m
    // deep at the source); too high and cells overshoot their neighbours and the surface rings.
    // At 250 the creek runs 5-17 cm deep and a still pool settles to within 1 mm.
    public const int GainPermille = 250;

    // Water added to each creek source cell per water step, mm (1 mm on a 1 m² cell = 1 L).
    // 5 source cells x 40 mm x 10 steps/s = 2,000 L/s, about 2 m³/s at 1x.
    public const int SourceInflowMmPerStep = 40;
}

// Virtual-pipes shallow water on the terrain heightmap (WAT-01). Each cell keeps a depth and
// a flow in each of four pipes to its neighbours; flow accelerates with the difference in
// water-surface height and is scaled so no cell ever gives away more water than it holds.
// Everything is integer mm, and the same integers leave one cell and arrive in the next,
// so water is conserved exactly apart from the source and the drain.
public sealed class WaterSystem : IReadOnlyWater
{
    // Pipe directions: +x, -x, +z, -z.
    private static readonly int[] Dx = { 1, -1, 0, 0 };
    private static readonly int[] Dz = { 0, 0, 1, -1 };
    private const int Pipes = 4;
    private const int DrainPipe = 0; // +x off the downstream edge

    private readonly int _width, _depth;
    private readonly int[] _depthMm;
    private readonly int[] _flowMm;  // [cell * Pipes + pipe], always >= 0
    private readonly int[] _headMm;  // scratch: ground + water surface for this step
    private readonly int[] _sourceCells;
    private long _addedMm, _drainedMm;

    // Ground height per cell in mm. Reading it from the terrain sums every layer of the column,
    // and doing that for all cells on every step was a large share of the water tick. It is
    // derived state: kept in step with the terrain via RefreshGround and left out of the hash.
    private readonly int[] _groundMm;

    public WaterSystem(IReadOnlyTerrain terrain, IReadOnlyList<int> sourceCells)
    {
        _width = terrain.Width;
        _depth = terrain.Depth;
        _depthMm = new int[_width * _depth];
        _flowMm = new int[_width * _depth * Pipes];
        _headMm = new int[_width * _depth];
        _groundMm = new int[_width * _depth];
        _sourceCells = new int[sourceCells.Count];
        for (int i = 0; i < _sourceCells.Length; i++) _sourceCells[i] = sourceCells[i];
        RefreshGround(terrain, new CellRect(0, 0, _width - 1, _depth - 1));
    }

    /// Re-reads ground height for the cells in rect. Must be called for every terrain change,
    /// before the next Step, or water will flow over ground that is no longer there.
    public void RefreshGround(IReadOnlyTerrain terrain, CellRect rect)
    {
        for (int z = rect.MinZ; z <= rect.MaxZ; z++)
        for (int x = rect.MinX; x <= rect.MaxX; x++)
            _groundMm[z * _width + x] = terrain.SurfaceHeightCm(x, z) * 10;
    }

    /// For the determinism check: true if the cache matches the terrain everywhere.
    public bool GroundMatches(IReadOnlyTerrain terrain)
    {
        for (int z = 0; z < _depth; z++)
        for (int x = 0; x < _width; x++)
            if (_groundMm[z * _width + x] != terrain.SurfaceHeightCm(x, z) * 10) return false;
        return true;
    }

    public int DepthMm(int x, int z) => _depthMm[z * _width + x];
    public long AddedMm => _addedMm;
    public long DrainedMm => _drainedMm;

    public long TotalMm
    {
        get
        {
            long total = 0;
            foreach (int d in _depthMm) total += d;
            return total;
        }
    }

    public void Step()
    {
        foreach (int cell in _sourceCells)
            _depthMm[cell] += WaterTuning.SourceInflowMmPerStep;
        _addedMm += (long)WaterTuning.SourceInflowMmPerStep * _sourceCells.Length;

        // Digs refresh the ground cache before the tick's water steps, so a dig still changes
        // flow on the very next step.
        for (int cell = 0; cell < _headMm.Length; cell++)
            _headMm[cell] = _groundMm[cell] + _depthMm[cell];

        // Pass 1: new pipe flows from the current state only, so cell order cannot matter.
        for (int z = 0; z < _depth; z++)
        for (int x = 0; x < _width; x++)
        {
            int cell = z * _width + x;
            long outflow = 0;
            for (int p = 0; p < Pipes; p++)
            {
                int nx = x + Dx[p], nz = z + Dz[p];
                int neighbourHead;
                if (nx >= 0 && nz >= 0 && nx < _width && nz < _depth)
                    neighbourHead = _headMm[nz * _width + nx];
                else if (p == DrainPipe)
                    neighbourHead = _headMm[cell] - _depthMm[cell]; // ground runs on level, water runs off
                else
                {
                    _flowMm[cell * Pipes + p] = 0; // other map edges are walls
                    continue;
                }

                int flow = _flowMm[cell * Pipes + p] * WaterTuning.DampingPermille / 1000
                         + (_headMm[cell] - neighbourHead) * WaterTuning.GainPermille / 1000;
                if (flow < 0) flow = 0;
                _flowMm[cell * Pipes + p] = flow;
                outflow += flow;
            }

            int available = _depthMm[cell];
            if (outflow > available)
                for (int p = 0; p < Pipes; p++)
                    _flowMm[cell * Pipes + p] = (int)(_flowMm[cell * Pipes + p] * (long)available / outflow);
        }

        // Pass 2: move water. Integer adds commute, so the result is order-independent,
        // and each cell's outflow is capped at its depth, so no depth ends negative.
        for (int z = 0; z < _depth; z++)
        for (int x = 0; x < _width; x++)
        {
            int cell = z * _width + x;
            for (int p = 0; p < Pipes; p++)
            {
                int flow = _flowMm[cell * Pipes + p];
                if (flow == 0) continue;
                _depthMm[cell] -= flow;
                int nx = x + Dx[p], nz = z + Dz[p];
                if (nx >= 0 && nz >= 0 && nx < _width && nz < _depth)
                    _depthMm[nz * _width + nx] += flow;
                else
                    _drainedMm += flow;
            }
        }
    }

    public void AppendHash(StateHasher hasher)
    {
        hasher.Add(_depthMm);
        hasher.Add(_flowMm);
        hasher.Add(_addedMm);
        hasher.Add(_drainedMm);
    }
}
