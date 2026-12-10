using System.Collections.Generic;
using Godot;
using GodotTerrain.Sim;

namespace GodotTerrain.View;

// Draws water as one translucent mesh per chunk and rebuilds only chunks whose water
// visibly changed, or whose ground was dug (the shoreline depends on ground height).
public partial class WaterView : Node3D
{
    // Still water wobbles by a mm or so as integer flows settle; ignoring that keeps
    // settled pools from rebuilding every tick.
    private const int RedrawThresholdMm = 2;

    private WaterChunk[,] _chunks = null!;
    private readonly HashSet<WaterChunk> _dirty = new();

    public int LastChunksRebuilt { get; private set; }

    public void Setup(IReadOnlyTerrain terrain, IReadOnlyWater water)
    {
        var material = new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.08f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };

        _chunks = new WaterChunk[ChunkMath.ChunkCount(terrain.Width), ChunkMath.ChunkCount(terrain.Depth)];
        for (int cz = 0; cz < _chunks.GetLength(1); cz++)
        for (int cx = 0; cx < _chunks.GetLength(0); cx++)
        {
            var chunk = new WaterChunk();
            AddChild(chunk);
            chunk.Setup(terrain, water,
                ChunkMath.FirstVertex(cx), ChunkMath.FirstVertex(cz),
                ChunkMath.LastVertex(cx, terrain.Width), ChunkMath.LastVertex(cz, terrain.Depth),
                material);
            _chunks[cx, cz] = chunk;
        }
    }

    /// Called once per sim tick, after the terrain view, with the terrain regions that changed.
    public void OnTick(IReadOnlyList<CellRect> terrainChanged)
    {
        foreach (var rect in terrainChanged)
        {
            var (firstX, lastX) = ChunkMath.ChunksTouching(rect.MinX - 1, rect.MaxX + 1, _chunks.GetLength(0));
            var (firstZ, lastZ) = ChunkMath.ChunksTouching(rect.MinZ - 1, rect.MaxZ + 1, _chunks.GetLength(1));
            for (int cz = firstZ; cz <= lastZ; cz++)
            for (int cx = firstX; cx <= lastX; cx++)
                _dirty.Add(_chunks[cx, cz]);
        }

        foreach (var chunk in _chunks)
            if (!_dirty.Contains(chunk) && chunk.HasVisiblyChanged(RedrawThresholdMm))
                _dirty.Add(chunk);

        foreach (var chunk in _dirty) chunk.Rebuild();
        LastChunksRebuilt = _dirty.Count;
        _dirty.Clear();
    }
}
