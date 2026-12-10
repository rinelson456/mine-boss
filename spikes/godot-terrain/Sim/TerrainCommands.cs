namespace GodotTerrain.Sim;

// Player actions reach the sim only as queued commands (ARC-04), so replays and
// future undo/multiplayer have a single entry point.
public interface ITerrainCommand
{
    CellRect Apply(TerrainGrid grid);
}

public sealed record DigCommand(int X, int Z, int RadiusCells, int DepthCm) : ITerrainCommand
{
    public CellRect Apply(TerrainGrid grid) => grid.Dig(X, Z, RadiusCells, DepthCm);
}
