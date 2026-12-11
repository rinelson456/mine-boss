namespace MineBoss.Sim;

/// <summary>
/// Layered material columns per cell, in integer cm (TER-01). Each column is a bottom layer (bedrock)
/// with a top height, plus a thickness for every layer above it, in content order. Materials are
/// content indices: nothing here names a material.
/// </summary>
public sealed class TerrainSystem : ISimSystem, IReadOnlyTerrain
{
    private readonly int _looseLayers;
    private readonly int[] _hardness;
    private readonly long _cellAreaCm2;
    private readonly int[] _bedrockTopCm;
    private readonly int[] _thicknessCm; // [cell * _looseLayers + layer]
    private readonly long[] _removedCm3;  // per loose layer
    private readonly int[] _creekCenterZ; // generation output the view reads; saved, but not sim-relevant so not hashed

    // Derived from the columns, so left out of the hash: surface heights, kept because summing
    // every layer on every read was a hot spot in the spike.
    private readonly int[] _surfaceCm;

    // Cells changed this tick. Not state: it only tells readers what to refresh.
    private readonly bool[] _changedFlag;
    private readonly List<int> _changed = new();
    private bool _changedSorted = true;

    public TerrainSystem(GameContent content)
    {
        TerrainSettings settings = content.Terrain;
        Width = settings.WidthCells;
        Depth = settings.DepthCells;
        CellSizeCm = settings.CellSizeCm;
        LayerCount = content.Layers.Count;
        _looseLayers = LayerCount - 1;
        _hardness = content.Layers.Select(l => l.Material.Hardness).ToArray();
        _cellAreaCm2 = (long)CellSizeCm * CellSizeCm;

        int cells = Width * Depth;
        _bedrockTopCm = new int[cells];
        _thicknessCm = new int[cells * _looseLayers];
        _removedCm3 = new long[_looseLayers];
        _surfaceCm = new int[cells];
        _changedFlag = new bool[cells];
        _creekCenterZ = new int[Width];
    }

    public string Name => "Terrain";

    public int Width { get; }

    public int Depth { get; }

    public int CellSizeCm { get; }

    public int LayerCount { get; }

    public int BottomLayer => LayerCount - 1;

    public IReadOnlyList<int> ChangedCells
    {
        get
        {
            if (!_changedSorted)
            {
                _changed.Sort();
                _changedSorted = true;
            }

            return _changed;
        }
    }

    public bool InBounds(int x, int z) => x >= 0 && z >= 0 && x < Width && z < Depth;

    public int CellIndex(int x, int z) => z * Width + x;

    public int SurfaceHeightCm(int x, int z) => _surfaceCm[CellIndex(x, z)];

    public int BedrockTopCm(int x, int z) => _bedrockTopCm[CellIndex(x, z)];

    public int ThicknessCm(int x, int z, int layer)
    {
        if (layer < 0 || layer >= LayerCount)
        {
            throw new ArgumentOutOfRangeException(nameof(layer));
        }

        return layer == BottomLayer ? 0 : _thicknessCm[CellIndex(x, z) * _looseLayers + layer];
    }

    public int ExposedLayer(int x, int z)
    {
        int baseIndex = CellIndex(x, z) * _looseLayers;
        for (int layer = 0; layer < _looseLayers; layer++)
        {
            if (_thicknessCm[baseIndex + layer] > 0)
            {
                return layer;
            }
        }

        return BottomLayer;
    }

    public bool AtBedrock(int x, int z) => _surfaceCm[CellIndex(x, z)] == _bedrockTopCm[CellIndex(x, z)];

    public long RemovedVolumeCm3(int layer) => layer == BottomLayer ? 0 : _removedCm3[layer];

    public int CreekCenterZ(int x) => _creekCenterZ[x];

    /// <summary>Starts a new tick's changed-cell set. Runs first in the system order.</summary>
    public void Step(SimWorld world)
    {
        foreach (int cell in _changed)
        {
            _changedFlag[cell] = false;
        }

        _changed.Clear();
        _changedSorted = true;
    }

    /// <summary>
    /// Digs straight down at one cell, top layer first, spending effort as it goes: each cm costs the
    /// layer's hardness (TER-02). Stops at <paramref name="maxCm"/>, at bedrock, or when the effort left
    /// can't pay for the next cm. Unspent effort is left in <paramref name="effort"/> for the caller.
    /// Removed volume is tallied per material, never just deleted (TER-03). Returns cm removed.
    /// </summary>
    internal int Dig(int x, int z, int maxCm, ref int effort)
    {
        int cell = CellIndex(x, z);
        int baseIndex = cell * _looseLayers;
        int removed = 0;
        for (int layer = 0; layer < _looseLayers && removed < maxCm; layer++)
        {
            ref int thickness = ref _thicknessCm[baseIndex + layer];
            if (thickness == 0)
            {
                continue;
            }

            int affordable = effort / _hardness[layer];
            int take = Math.Min(Math.Min(thickness, maxCm - removed), affordable);
            if (take == 0)
            {
                break; // not enough effort for a whole cm of this layer; the rest carries over
            }

            thickness -= take;
            effort -= take * _hardness[layer];
            removed += take;
            _removedCm3[layer] += take * _cellAreaCm2;
        }

        if (removed > 0)
        {
            _surfaceCm[cell] -= removed;
            MarkChanged(cell);
        }

        return removed;
    }

    internal void SetColumn(int x, int z, int bedrockTopCm, ReadOnlySpan<int> looseThicknessCm)
    {
        int cell = CellIndex(x, z);
        _bedrockTopCm[cell] = bedrockTopCm;
        int surface = bedrockTopCm;
        for (int layer = 0; layer < _looseLayers; layer++)
        {
            _thicknessCm[cell * _looseLayers + layer] = looseThicknessCm[layer];
            surface += looseThicknessCm[layer];
        }

        _surfaceCm[cell] = surface;
    }

    internal void SetCreekCenterZ(int x, int z) => _creekCenterZ[x] = z;

    public void AppendHash(StateHasher hasher)
    {
        hasher.Add(Width);
        hasher.Add(Depth);
        hasher.AddAll(_bedrockTopCm);
        hasher.AddAll(_thicknessCm);
        hasher.AddAll(_removedCm3);
    }

    public void WriteState(SaveWriter writer)
    {
        writer.Write(Width);
        writer.Write(Depth);
        writer.Write(_bedrockTopCm);
        writer.Write(_thicknessCm);
        writer.Write(_removedCm3);
        writer.Write(_creekCenterZ);
    }

    /// <summary>Loads the columns and the removed-material ledger, then rebuilds surface heights from them.</summary>
    public void ReadState(SaveReader reader)
    {
        int width = reader.ReadInt();
        int depth = reader.ReadInt();
        if (width != Width || depth != Depth)
        {
            throw new SaveLoadException($"The save's map is {width}x{depth} cells; this map is {Width}x{Depth}.");
        }

        reader.ReadInto(_bedrockTopCm, "bedrock heights");
        reader.ReadInto(_thicknessCm, "layer thicknesses");
        reader.ReadInto(_removedCm3, "removed material");
        reader.ReadInto(_creekCenterZ, "creek centre line");

        for (int cell = 0; cell < _surfaceCm.Length; cell++)
        {
            int surface = _bedrockTopCm[cell];
            for (int layer = 0; layer < _looseLayers; layer++)
            {
                int thickness = _thicknessCm[cell * _looseLayers + layer];
                if (thickness < 0)
                {
                    throw SaveReader.Corrupt($"negative layer thickness at cell {cell}");
                }

                surface += thickness;
            }

            _surfaceCm[cell] = surface;
        }

        // The changed set only tells readers what to refresh after a tick; a loaded view rebuilds everything.
        foreach (int cell in _changed)
        {
            _changedFlag[cell] = false;
        }

        _changed.Clear();
        _changedSorted = true;
    }

    private void MarkChanged(int cell)
    {
        if (_changedFlag[cell])
        {
            return;
        }

        _changedFlag[cell] = true;
        if (_changed.Count > 0 && _changed[^1] > cell)
        {
            _changedSorted = false;
        }

        _changed.Add(cell);
    }
}
