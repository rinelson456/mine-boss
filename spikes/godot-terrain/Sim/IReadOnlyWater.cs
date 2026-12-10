namespace GodotTerrain.Sim;

// Read-only view of water state for the view layer (CLAUDE.md rule 1).
// One cell is 1 m², so 1 mm of depth is 1 litre; /1000 gives m³.
public interface IReadOnlyWater
{
    int DepthMm(int x, int z);
    long TotalMm { get; }
    long AddedMm { get; }
    long DrainedMm { get; }
}
