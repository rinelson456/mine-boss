using System.Collections.Generic;
using Godot;
using MineBoss.Sim;

namespace MineBoss.Game.View;

/// <summary>
/// Draws water as one translucent mesh per chunk. The sim changes only at 10 Hz, so the view keeps the
/// last two tick snapshots and interpolates every frame. Only chunks whose water is moving, or whose
/// ground was dug, are rebuilt; still pools that only flicker by a millimetre are left alone.
/// </summary>
public partial class WaterView : Node3D
{
    // Integer flows leave still water flipping by 1 mm per step; below this a chunk counts as still.
    private const int MotionThresholdMm = 2;

    private IReadOnlyTerrain _terrain = null!;
    private IReadOnlyWater _water = null!;
    private int[] _previousMm = null!;
    private int[] _currentMm = null!;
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
        {
            for (int cx = 0; cx < _chunks.GetLength(0); cx++)
            {
                var chunk = new WaterChunk();
                AddChild(chunk);
                chunk.Setup(
                    terrain,
                    this,
                    ChunkMath.FirstVertex(cx),
                    ChunkMath.FirstVertex(cz),
                    ChunkMath.LastVertex(cx, terrain.Width),
                    ChunkMath.LastVertex(cz, terrain.Depth),
                    material);
                _chunks[cx, cz] = chunk;
            }
        }
    }

    /// <summary>Depth as drawn this frame: linear between the last two ticks.</summary>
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

    /// <summary>Called after every sim tick with the cells the terrain changed. Picks the chunks to animate until the next tick.</summary>
    public void OnTick(IReadOnlyList<int> changedCells)
    {
        (_previousMm, _currentMm) = (_currentMm, _previousMm);
        Snapshot(_currentMm);

        _active.Clear();
        int width = _terrain.Width;
        foreach (int cell in changedCells)
        {
            int x = cell % width;
            int z = cell / width;
            // Two cells of margin: smoothing reaches one cell, its normals one more.
            (int firstX, int lastX) = ChunkMath.ChunksTouching(x - 2, x + 2, _chunks.GetLength(0));
            (int firstZ, int lastZ) = ChunkMath.ChunksTouching(z - 2, z + 2, _chunks.GetLength(1));
            for (int cz = firstZ; cz <= lastZ; cz++)
            {
                for (int cx = firstX; cx <= lastX; cx++)
                {
                    _active.Add(_chunks[cx, cz]);
                }
            }
        }

        foreach (WaterChunk chunk in _chunks)
        {
            if (!_active.Contains(chunk) && chunk.NeedsAnimation(MotionThresholdMm))
            {
                _active.Add(chunk);
            }
        }
    }

    /// <summary>Called every frame with how far we are between the last tick and the next (0..1).</summary>
    public void Render(float alpha)
    {
        _alpha = Mathf.Clamp(alpha, 0f, 1f);
        foreach (WaterChunk chunk in _active)
        {
            chunk.Rebuild();
        }
    }

    private void Snapshot(int[] into)
    {
        int width = _terrain.Width;
        for (int z = 0; z < _terrain.Depth; z++)
        {
            for (int x = 0; x < width; x++)
            {
                into[z * width + x] = _water.DepthMm(x, z);
            }
        }
    }
}
