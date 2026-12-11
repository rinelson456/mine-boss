using Godot;
using MineBoss.Sim;

namespace MineBoss.Game.View;

/// <summary>
/// One mesh per 32x32 block of cells. Vertices sit on cell centres; each chunk includes the first
/// row/column of its neighbour so adjacent chunks share edge vertices and never gap. All buffers are
/// allocated once in Setup and reused, so digging creates no garbage here.
/// </summary>
public partial class TerrainChunk : MeshInstance3D
{
    private IReadOnlyTerrain _terrain = null!;
    private LayerPalette _palette = null!;
    private float _cellSizeM;
    private int _x0;
    private int _z0;
    private int _nx;
    private int _nz;
    private readonly ArrayMesh _mesh = new();

    private float[] _heights = null!; // (nx + 2) x (nz + 2): one-cell ring for normals
    private Vector3[] _vertices = null!;
    private Vector3[] _normals = null!;
    private Color[] _colors = null!;
    private int[] _indices = null!; // topology never changes, so built once
    private readonly Godot.Collections.Array _arrays = new();

    // Passed explicitly: left out, Godot's C# binding allocates a new (finalizable) Array and
    // Dictionary on every call, and those made garbage collections far more expensive (spike finding).
    private static readonly Godot.Collections.Array<Godot.Collections.Array> NoBlendShapes = new();
    private static readonly Godot.Collections.Dictionary NoLods = new();

    // A Variant holding packed-array data carries a finalizable disposer. Left to the GC, a few dozen per
    // frame made collections pause 10-26 ms in the spike; disposing now frees the native copy at once.
    private void SetArray(Mesh.ArrayType slot, Variant value)
    {
        using (value)
        {
            _arrays[(int)slot] = value;
        }
    }

    public void Setup(IReadOnlyTerrain terrain, LayerPalette palette, int x0, int z0, int x1, int z1, Material material)
    {
        _terrain = terrain;
        _palette = palette;
        _cellSizeM = terrain.CellSizeCm / 100f;
        (_x0, _z0) = (x0, z0);
        (_nx, _nz) = (x1 - x0 + 1, z1 - z0 + 1);
        Mesh = _mesh;
        MaterialOverride = material;
        Name = $"Terrain_{x0 / ChunkMath.ChunkSize}_{z0 / ChunkMath.ChunkSize}";

        _heights = new float[(_nx + 2) * (_nz + 2)];
        _vertices = new Vector3[_nx * _nz];
        _normals = new Vector3[_nx * _nz];
        _colors = new Color[_nx * _nz];
        _indices = new int[(_nx - 1) * (_nz - 1) * 6];
        int k = 0;
        for (int z = 0; z < _nz - 1; z++)
        {
            for (int x = 0; x < _nx - 1; x++)
            {
                int a = z * _nx + x;
                int b = a + 1;
                int c = a + _nx;
                int d = c + 1;
                // Clockwise seen from above: Godot's front-face winding.
                _indices[k++] = a;
                _indices[k++] = b;
                _indices[k++] = c;
                _indices[k++] = b;
                _indices[k++] = d;
                _indices[k++] = c;
            }
        }

        _arrays.Resize((int)Mesh.ArrayType.Max);
        Rebuild();
    }

    public void Rebuild()
    {
        int hw = _nx + 2;
        for (int z = 0; z < _nz + 2; z++)
        {
            for (int x = 0; x < hw; x++)
            {
                int gx = Mathf.Clamp(_x0 - 1 + x, 0, _terrain.Width - 1);
                int gz = Mathf.Clamp(_z0 - 1 + z, 0, _terrain.Depth - 1);
                _heights[z * hw + x] = _terrain.SurfaceHeightCm(gx, gz) / 100f;
            }
        }

        for (int z = 0; z < _nz; z++)
        {
            for (int x = 0; x < _nx; x++)
            {
                int gx = _x0 + x;
                int gz = _z0 + z;
                int i = z * _nx + x;
                int h = (z + 1) * hw + (x + 1);
                _vertices[i] = new Vector3(gx * _cellSizeM, _heights[h], gz * _cellSizeM);
                // Central differences that read across the chunk edge, so shading is seamless.
                _normals[i] = new Vector3(_heights[h - 1] - _heights[h + 1], 2f * _cellSizeM, _heights[h - hw] - _heights[h + hw]).Normalized();
                _colors[i] = Shade(_palette[_terrain.ExposedLayer(gx, gz)], gx, gz);
            }
        }

        SetArray(Mesh.ArrayType.Vertex, Variant.CreateFrom(_vertices));
        SetArray(Mesh.ArrayType.Normal, Variant.CreateFrom(_normals));
        SetArray(Mesh.ArrayType.Color, Variant.CreateFrom(_colors));
        SetArray(Mesh.ArrayType.Index, Variant.CreateFrom(_indices));

        _mesh.ClearSurfaces();
        _mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, _arrays, NoBlendShapes, NoLods);
    }

    // Slight per-cell brightness jitter so flat ground shows the grid scale. RGB is the shaded exposed-layer
    // colour (exposed mode); alpha is the jitter itself, which the strata shader applies to its own colour.
    private static Color Shade(Color color, int x, int z)
    {
        int hash = (x * 73856093) ^ (z * 19349663);
        float f = 0.94f + (hash & 0xFF) / 255f * 0.12f;
        return new Color(color.R * f, color.G * f, color.B * f, f);
    }
}
