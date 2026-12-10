namespace GodotTerrain.Sim;

// The view layer only ever sees terrain through this interface, so it cannot
// change sim state except by queueing commands (CLAUDE.md rules 1 and 3).
public interface IReadOnlyTerrain
{
    int Width { get; }
    int Depth { get; }

    int SurfaceHeightCm(int x, int z);
    int ThicknessCm(int x, int z, Layer layer);
    Layer ExposedLayer(int x, int z);

    // Depth-centimetres summed over all cells dug; one cell is 1 m², so /100 gives m³.
    long RemovedCm(Layer layer);
}
