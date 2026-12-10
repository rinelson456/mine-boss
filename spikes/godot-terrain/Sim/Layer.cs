namespace GodotTerrain.Sim;

// Placer-ground stratigraphy, top to bottom. The numeric order is the dig order:
// a pick works down through the column, so lower values are always exposed first.
public enum Layer
{
    Topsoil = 0,
    Overburden = 1,
    Gravel = 2,
    PayStreak = 3,
    Bedrock = 4,
}

public readonly record struct CellRect(int MinX, int MinZ, int MaxX, int MaxZ)
{
    public static readonly CellRect Empty = new(0, 0, -1, -1);
    public bool IsEmpty => MaxX < MinX || MaxZ < MinZ;
}
