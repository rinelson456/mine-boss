using Godot;
using GodotTerrain.Sim;

namespace GodotTerrain.View;

// Translucent water surface for one 32x32 chunk. Wet vertices sit on the water surface;
// dry vertices are tucked just under the ground so the shoreline hides beneath the terrain.
public partial class WaterChunk : MeshInstance3D
{
    public const int WetMm = 5;                  // thinner films are not drawn
    private const float DryTuckM = 0.05f;        // how far dry edge vertices sink under the ground
    private const float SurfaceLiftM = 0.01f;    // keeps shallow water from z-fighting the ground
    private const int FullOpacityDepthMm = 400;

    private static readonly Color WaterColor = new(0.20f, 0.42f, 0.60f);

    private IReadOnlyTerrain _terrain = null!;
    private IReadOnlyWater _water = null!;
    private int _x0, _z0, _x1, _z1; // inclusive vertex range, same as the terrain chunk
    private int[] _drawnMm = null!;  // depths as last drawn, to detect visible change
    private readonly ArrayMesh _mesh = new();

    private int Nx => _x1 - _x0 + 1;

    public void Setup(IReadOnlyTerrain terrain, IReadOnlyWater water, int x0, int z0, int x1, int z1, Material material)
    {
        _terrain = terrain;
        _water = water;
        (_x0, _z0, _x1, _z1) = (x0, z0, x1, z1);
        _drawnMm = new int[(x1 - x0 + 1) * (z1 - z0 + 1)];
        Mesh = _mesh;
        MaterialOverride = material;
        CastShadow = ShadowCastingSetting.Off;
        Name = $"Water_{x0 / ChunkMath.ChunkSize}_{z0 / ChunkMath.ChunkSize}";
        Rebuild();
    }

    /// True if any cell's depth moved by at least thresholdMm since the last rebuild.
    /// Each chunk keeps its own copy, so a shared edge vertex is tracked by both chunks.
    public bool HasVisiblyChanged(int thresholdMm)
    {
        int nx = Nx;
        for (int z = _z0; z <= _z1; z++)
        for (int x = _x0; x <= _x1; x++)
        {
            int diff = _water.DepthMm(x, z) - _drawnMm[(z - _z0) * nx + (x - _x0)];
            if (diff >= thresholdMm || diff <= -thresholdMm) return true;
        }
        return false;
    }

    public void Rebuild()
    {
        int nx = Nx, nz = _z1 - _z0 + 1;
        var vertices = new Vector3[nx * nz];
        var normals = new Vector3[nx * nz];
        var colors = new Color[nx * nz];
        var wet = new bool[nx * nz];

        for (int z = 0; z < nz; z++)
        for (int x = 0; x < nx; x++)
        {
            int gx = _x0 + x, gz = _z0 + z, i = z * nx + x;
            int depthMm = _water.DepthMm(gx, gz);
            _drawnMm[i] = depthMm;
            wet[i] = depthMm >= WetMm;

            vertices[i] = new Vector3(gx * TerrainChunk.CellSizeM, SurfaceM(gx, gz), gz * TerrainChunk.CellSizeM);
            normals[i] = new Vector3(SurfaceM(gx - 1, gz) - SurfaceM(gx + 1, gz), 2f * TerrainChunk.CellSizeM,
                                     SurfaceM(gx, gz - 1) - SurfaceM(gx, gz + 1)).Normalized();

            // Deeper water reads darker and more opaque, so depth is visible at a glance.
            float t = Mathf.Min(depthMm, FullOpacityDepthMm) / (float)FullOpacityDepthMm;
            colors[i] = new Color(WaterColor.R, WaterColor.G, WaterColor.B, 0.35f + 0.45f * t);
        }

        var indices = new System.Collections.Generic.List<int>();
        for (int z = 0; z < nz - 1; z++)
        for (int x = 0; x < nx - 1; x++)
        {
            int a = z * nx + x, b = a + 1, c = a + nx, d = c + 1;
            if (!(wet[a] || wet[b] || wet[c] || wet[d])) continue;
            indices.Add(a); indices.Add(b); indices.Add(c);
            indices.Add(b); indices.Add(d); indices.Add(c);
        }

        _mesh.ClearSurfaces();
        if (indices.Count == 0) return; // dry chunk: no surface at all

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        _mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    }

    private float SurfaceM(int x, int z)
    {
        x = Mathf.Clamp(x, 0, _terrain.Width - 1);
        z = Mathf.Clamp(z, 0, _terrain.Depth - 1);
        if (IsWet(x, z)) return WetSurfaceM(x, z);

        // A dry vertex on a shoreline takes the level of its wet neighbours, so the water's edge
        // stays flat and runs into the bank. Tucking it under its own ground instead stretched
        // the water up steep ditch walls, where it poked through the terrain.
        float sum = 0f;
        int wetNeighbours = 0;
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            int nx = x + dx, nz = z + dz;
            if ((dx == 0 && dz == 0) || nx < 0 || nz < 0 || nx >= _terrain.Width || nz >= _terrain.Depth) continue;
            if (!IsWet(nx, nz)) continue;
            sum += WetSurfaceM(nx, nz);
            wetNeighbours++;
        }

        float tuckedM = _terrain.SurfaceHeightCm(x, z) / 100f - DryTuckM;
        return wetNeighbours == 0 ? tuckedM : Mathf.Min(sum / wetNeighbours, tuckedM);
    }

    private bool IsWet(int x, int z) => _water.DepthMm(x, z) >= WetMm;

    private float WetSurfaceM(int x, int z) =>
        _terrain.SurfaceHeightCm(x, z) / 100f + _water.DepthMm(x, z) / 1000f + SurfaceLiftM;
}
