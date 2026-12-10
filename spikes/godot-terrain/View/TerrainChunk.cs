using Godot;
using GodotTerrain.Sim;

namespace GodotTerrain.View;

// One mesh per 32x32 block of cells. Vertices sit on cell centres, and each chunk includes
// the first row/column of its neighbour so adjacent chunks share edge vertices and never gap.
public partial class TerrainChunk : MeshInstance3D
{
    public const float CellSizeM = TerrainGrid.CellSizeCm / 100f;

    private IReadOnlyTerrain _terrain = null!;
    private int _x0, _z0, _x1, _z1; // inclusive vertex range
    private readonly ArrayMesh _mesh = new();

    public void Setup(IReadOnlyTerrain terrain, int x0, int z0, int x1, int z1, Material material)
    {
        _terrain = terrain;
        (_x0, _z0, _x1, _z1) = (x0, z0, x1, z1);
        Mesh = _mesh;
        MaterialOverride = material;
        Name = $"Chunk_{x0 / TerrainView.ChunkSize}_{z0 / TerrainView.ChunkSize}";
        Rebuild();
    }

    public void Rebuild()
    {
        int nx = _x1 - _x0 + 1, nz = _z1 - _z0 + 1;
        var vertices = new Vector3[nx * nz];
        var normals = new Vector3[nx * nz];
        var colors = new Color[nx * nz];

        for (int z = 0; z < nz; z++)
        for (int x = 0; x < nx; x++)
        {
            int gx = _x0 + x, gz = _z0 + z, i = z * nx + x;
            vertices[i] = new Vector3(gx * CellSizeM, HeightM(gx, gz), gz * CellSizeM);

            // Central differences; reads across the chunk edge so shading is seamless.
            float left = HeightM(gx - 1, gz), right = HeightM(gx + 1, gz);
            float back = HeightM(gx, gz - 1), front = HeightM(gx, gz + 1);
            normals[i] = new Vector3(left - right, 2f * CellSizeM, back - front).Normalized();

            colors[i] = Shade(LayerColors.For(_terrain.ExposedLayer(gx, gz)), gx, gz);
        }

        var indices = new int[(nx - 1) * (nz - 1) * 6];
        int k = 0;
        for (int z = 0; z < nz - 1; z++)
        for (int x = 0; x < nx - 1; x++)
        {
            int a = z * nx + x, b = a + 1, c = a + nx, d = c + 1;
            // Clockwise seen from above: Godot's front-face winding.
            indices[k++] = a; indices[k++] = b; indices[k++] = c;
            indices[k++] = b; indices[k++] = d; indices[k++] = c;
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices;

        _mesh.ClearSurfaces();
        _mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    }

    private float HeightM(int x, int z)
    {
        x = Mathf.Clamp(x, 0, _terrain.Width - 1);
        z = Mathf.Clamp(z, 0, _terrain.Depth - 1);
        return _terrain.SurfaceHeightCm(x, z) / 100f;
    }

    // Slight per-cell brightness jitter so flat areas show the grid scale.
    private static Color Shade(Color color, int x, int z)
    {
        int hash = (x * 73856093) ^ (z * 19349663);
        float f = 0.94f + (hash & 0xFF) / 255f * 0.12f;
        return new Color(color.R * f, color.G * f, color.B * f);
    }
}
