using System;

namespace GodotTerrain.Sim;

// One material column per cell. Everything is integer centimetres so a dig gives
// bit-identical results on every run and machine (ARC-03); floats only appear in the view.
public sealed class TerrainGrid : IReadOnlyTerrain
{
    public const int CellSizeCm = 100;
    public const int LooseLayerCount = 4; // all layers above bedrock

    private readonly int[] _bedrockTopCm;
    private readonly int[] _thicknessCm; // [cell * LooseLayerCount + layer]
    private readonly long[] _removedCm = new long[LooseLayerCount];

    public int Width { get; }
    public int Depth { get; }

    public TerrainGrid(int width, int depth)
    {
        Width = width;
        Depth = depth;
        _bedrockTopCm = new int[width * depth];
        _thicknessCm = new int[width * depth * LooseLayerCount];
    }

    public bool InBounds(int x, int z) => x >= 0 && z >= 0 && x < Width && z < Depth;

    private int Index(int x, int z) => z * Width + x;

    public void SetColumn(int x, int z, int bedrockTopCm, ReadOnlySpan<int> looseThicknessCm)
    {
        int cell = Index(x, z);
        _bedrockTopCm[cell] = bedrockTopCm;
        for (int l = 0; l < LooseLayerCount; l++)
            _thicknessCm[cell * LooseLayerCount + l] = looseThicknessCm[l];
    }

    public int SurfaceHeightCm(int x, int z)
    {
        int cell = Index(x, z);
        int height = _bedrockTopCm[cell];
        for (int l = 0; l < LooseLayerCount; l++)
            height += _thicknessCm[cell * LooseLayerCount + l];
        return height;
    }

    public int ThicknessCm(int x, int z, Layer layer)
    {
        // Bedrock has no meaningful thickness for placer work: it is the floor you dig to.
        if (layer == Layer.Bedrock) return 0;
        return _thicknessCm[Index(x, z) * LooseLayerCount + (int)layer];
    }

    public Layer ExposedLayer(int x, int z)
    {
        int cell = Index(x, z);
        for (int l = 0; l < LooseLayerCount; l++)
            if (_thicknessCm[cell * LooseLayerCount + l] > 0) return (Layer)l;
        return Layer.Bedrock;
    }

    public long RemovedCm(Layer layer) => layer == Layer.Bedrock ? 0 : _removedCm[(int)layer];

    public void AppendHash(StateHasher hasher)
    {
        hasher.Add(_bedrockTopCm);
        hasher.Add(_thicknessCm);
        foreach (long removed in _removedCm) hasher.Add(removed);
    }

    /// Strips up to depthCm from each cell in a disc, top layer first, stopping at bedrock.
    /// Removed material is tallied rather than discarded (TER-03). Returns the cells that changed
    /// so only those parts of the view need rebuilding (TER-05).
    public CellRect Dig(int centerX, int centerZ, int radiusCells, int depthCm)
    {
        int minX = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxZ = int.MinValue;
        int r2 = radiusCells * radiusCells;

        for (int dz = -radiusCells; dz <= radiusCells; dz++)
        for (int dx = -radiusCells; dx <= radiusCells; dx++)
        {
            if (dx * dx + dz * dz > r2) continue;
            int x = centerX + dx, z = centerZ + dz;
            if (!InBounds(x, z)) continue;

            int baseIndex = Index(x, z) * LooseLayerCount;
            int remaining = depthCm;
            bool changed = false;
            for (int l = 0; l < LooseLayerCount && remaining > 0; l++)
            {
                int take = Math.Min(remaining, _thicknessCm[baseIndex + l]);
                if (take == 0) continue;
                _thicknessCm[baseIndex + l] -= take;
                _removedCm[l] += take;
                remaining -= take;
                changed = true;
            }

            if (!changed) continue;
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
            minZ = Math.Min(minZ, z); maxZ = Math.Max(maxZ, z);
        }

        return minX == int.MaxValue ? CellRect.Empty : new CellRect(minX, minZ, maxX, maxZ);
    }
}
