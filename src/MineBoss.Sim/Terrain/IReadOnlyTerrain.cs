namespace MineBoss.Sim;

/// <summary>What the view may read of the terrain. It never gets the writable system (CLAUDE.md rule 1).</summary>
public interface IReadOnlyTerrain
{
    int Width { get; }

    int Depth { get; }

    int CellSizeCm { get; }

    /// <summary>Number of layers including the bottom one; indices match GameContent.Layers.</summary>
    int LayerCount { get; }

    bool InBounds(int x, int z);

    int SurfaceHeightCm(int x, int z);

    int BedrockTopCm(int x, int z);

    /// <summary>Thickness of a layer above the bottom one. The bottom layer has no thickness.</summary>
    int ThicknessCm(int x, int z, int layer);

    /// <summary>The topmost layer with material left; the bottom layer once everything above is gone.</summary>
    int ExposedLayer(int x, int z);

    /// <summary>Volume dug out of a layer so far, in cm³ (TER-03). Exact integers; litres = cm³ / 1000.</summary>
    long RemovedVolumeCm3(int layer);

    /// <summary>
    /// Cells changed during the last tick, as cell indices (z * Width + x), ascending, no duplicates (TER-05).
    /// Read it after each Step: the next tick starts a new set.
    /// </summary>
    IReadOnlyList<int> ChangedCells { get; }

    /// <summary>Creek centre line from generation: the z of the creek at each x.</summary>
    int CreekCenterZ(int x);
}
