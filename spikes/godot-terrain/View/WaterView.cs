using System.Collections.Generic;
using Godot;
using GodotTerrain.Sim;

namespace GodotTerrain.View;

// Draws water as one translucent mesh per chunk. The sim only changes at 10 Hz, so the view
// keeps the last two tick snapshots and interpolates between them every frame. Only chunks
// whose water is actually moving (or whose ground was dug) are rebuilt, each frame, until they
// settle; still pools that only flicker by a millimetre are left alone.
public partial class WaterView : Node3D
{
    // Integer flows leave still water flipping by 1 mm per step; below this, a chunk counts as still.
    private const int MotionThresholdMm = 2;

    private IReadOnlyTerrain _terrain = null!;
    private IReadOnlyWater _water = null!;
    private int[] _previousMm = null!, _currentMm = null!;
    private float _alpha = 1f;
    private WaterChunk[,] _chunks = null!;
    private readonly HashSet<WaterChunk> _active = new();

    public int ActiveChunks => _active.Count;

    public void Setup(IReadOnlyTerrain terrain, IReadOnlyWater water)
    {
        _terrain = terrain;
        _water = water;
        _previousMm = new int[terrain.Width * terrain.Depth];
        _currentMm = new int[terrain.Width * terrain.Depth];
        Snapshot(_currentMm);
        Snapshot(_previousMm);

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
            chunk.Setup(terrain, this,
                ChunkMath.FirstVertex(cx), ChunkMath.FirstVertex(cz),
                ChunkMath.LastVertex(cx, terrain.Width), ChunkMath.LastVertex(cz, terrain.Depth),
                material);
            _chunks[cx, cz] = chunk;
        }
    }

    /// Depth as drawn this frame: linear between the last two ticks.
    public float DepthMm(int x, int z)
    {
        int i = z * _terrain.Width + x;
        return _previousMm[i] + (_currentMm[i] - _previousMm[i]) * _alpha;
    }

    public int TickDeltaMm(int x, int z)
    {
        int i = z * _terrain.Width + x;
        return _currentMm[i] - _previousMm[i];
    }

    /// Called once per sim tick with the terrain regions that changed. Decides which chunks
    /// animate until the next tick.
    public void OnTick(IReadOnlyList<CellRect> terrainChanged)
    {
        (_previousMm, _currentMm) = (_currentMm, _previousMm);
        Snapshot(_currentMm);

        _active.Clear();
        foreach (var rect in terrainChanged)
        {
            // Two cells of margin: smoothing reaches one cell, its normals one more.
            var (firstX, lastX) = ChunkMath.ChunksTouching(rect.MinX - 2, rect.MaxX + 2, _chunks.GetLength(0));
            var (firstZ, lastZ) = ChunkMath.ChunksTouching(rect.MinZ - 2, rect.MaxZ + 2, _chunks.GetLength(1));
            for (int cz = firstZ; cz <= lastZ; cz++)
            for (int cx = firstX; cx <= lastX; cx++)
                _active.Add(_chunks[cx, cz]);
        }

        foreach (var chunk in _chunks)
            if (!_active.Contains(chunk) && chunk.NeedsAnimation(MotionThresholdMm))
                _active.Add(chunk);
    }

    /// Called every frame with how far we are between the last tick and the next (0..1).
    public void Render(float alpha)
    {
        _alpha = Mathf.Clamp(alpha, 0f, 1f);
        foreach (var chunk in _active) chunk.Rebuild();
    }

    private void Snapshot(int[] into)
    {
        int width = _terrain.Width;
        for (int z = 0; z < _terrain.Depth; z++)
        for (int x = 0; x < width; x++)
            into[z * width + x] = _water.DepthMm(x, z);
    }
}
