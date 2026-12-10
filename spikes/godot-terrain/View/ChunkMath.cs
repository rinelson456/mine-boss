using System;

namespace GodotTerrain.View;

// Chunk i owns vertices [32i, 32i + 32]: it includes its neighbour's first row/column so
// adjacent meshes share edge vertices and never gap. A vertex on a boundary is in two chunks.
public static class ChunkMath
{
    public const int ChunkSize = 32;

    public static int ChunkCount(int cells) => (cells + ChunkSize - 1) / ChunkSize;

    public static int FirstVertex(int chunk) => chunk * ChunkSize;

    public static int LastVertex(int chunk, int cells) => Math.Min(chunk * ChunkSize + ChunkSize, cells - 1);

    /// Inclusive range of chunks containing any vertex in [minVertex, maxVertex].
    public static (int First, int Last) ChunksTouching(int minVertex, int maxVertex, int chunkCount) =>
        (Math.Max(0, (minVertex - 1) / ChunkSize), Math.Min(maxVertex / ChunkSize, chunkCount - 1));
}
