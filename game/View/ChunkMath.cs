using System;

namespace MineBoss.Game.View;

/// <summary>
/// Chunk i owns vertices [32i, 32i + 32]: it includes its neighbour's first row/column so adjacent
/// meshes share edge vertices and never gap. A vertex on a boundary belongs to two chunks.
/// </summary>
public static class ChunkMath
{
    public const int ChunkSize = 32;

    public static int ChunkCount(int cells) => (cells + ChunkSize - 1) / ChunkSize;

    public static int FirstVertex(int chunk) => chunk * ChunkSize;

    public static int LastVertex(int chunk, int cells) => Math.Min(chunk * ChunkSize + ChunkSize, cells - 1);

    /// <summary>Inclusive range of chunks containing any vertex in [minVertex, maxVertex].</summary>
    public static (int First, int Last) ChunksTouching(int minVertex, int maxVertex, int chunkCount) =>
        (Math.Max(0, (minVertex - 1) / ChunkSize), Math.Min(Math.Max(maxVertex, 0) / ChunkSize, chunkCount - 1));
}
