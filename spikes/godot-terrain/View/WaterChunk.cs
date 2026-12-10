using System.Collections.Generic;
using Godot;
using GodotTerrain.Sim;

namespace GodotTerrain.View;

// Translucent water surface for one 32x32 chunk. Each vertex height is the average water
// surface of the wet cells around it (3x3), which hides per-cell flow fluctuations; dry
// shoreline vertices take their wet neighbours' level so the edge runs flat into the bank.
public partial class WaterChunk : MeshInstance3D
{
    public const float WetMm = 5f;               // thinner films are not drawn
    private const float FadeInMm = 30f;          // shoreline alpha ramps up over this depth
    private const float DryTuckM = 0.05f;        // how far dry vertices sink under the ground
    private const float SurfaceLiftM = 0.01f;    // keeps shallow water from z-fighting the ground
    private const float FullOpacityDepthMm = 400f;
    private const int Pad = 2;                   // smoothing needs 1 cell beyond the chunk, normals 1 more

    private static readonly Color WaterColor = new(0.20f, 0.42f, 0.60f);

    private IReadOnlyTerrain _terrain = null!;
    private WaterView _source = null!;
    private int _x0, _z0, _x1, _z1;  // inclusive vertex range, same as the terrain chunk
    private float[] _drawnMm = null!; // depths as last drawn, to catch slow drift
    private readonly ArrayMesh _mesh = new();

    private int Nx => _x1 - _x0 + 1;
    private int Nz => _z1 - _z0 + 1;

    public void Setup(IReadOnlyTerrain terrain, WaterView source, int x0, int z0, int x1, int z1, Material material)
    {
        _terrain = terrain;
        _source = source;
        (_x0, _z0, _x1, _z1) = (x0, z0, x1, z1);
        _drawnMm = new float[Nx * Nz];
        Mesh = _mesh;
        MaterialOverride = material;
        CastShadow = ShadowCastingSetting.Off;
        Name = $"Water_{x0 / ChunkMath.ChunkSize}_{z0 / ChunkMath.ChunkSize}";
        Rebuild();
    }

    /// True if water in or next to this chunk moved by at least thresholdMm this tick, or has
    /// crept that far from what was last drawn (a pool filling 1 mm per tick never trips the first test).
    public bool NeedsAnimation(int thresholdMm)
    {
        int minX = Mathf.Max(_x0 - Pad, 0), maxX = Mathf.Min(_x1 + Pad, _terrain.Width - 1);
        int minZ = Mathf.Max(_z0 - Pad, 0), maxZ = Mathf.Min(_z1 + Pad, _terrain.Depth - 1);
        for (int z = minZ; z <= maxZ; z++)
        for (int x = minX; x <= maxX; x++)
        {
            int delta = _source.TickDeltaMm(x, z);
            if (delta >= thresholdMm || delta <= -thresholdMm) return true;
        }

        int nx = Nx;
        for (int z = _z0; z <= _z1; z++)
        for (int x = _x0; x <= _x1; x++)
        {
            float drift = _source.DepthMm(x, z) - _drawnMm[(z - _z0) * nx + (x - _x0)];
            if (drift >= thresholdMm || drift <= -thresholdMm) return true;
        }
        return false;
    }

    public void Rebuild()
    {
        int nx = Nx, nz = Nz;

        // Sample depth and ground once over the padded area; everything below reads these.
        int pw = nx + 2 * Pad, ph = nz + 2 * Pad;
        var depth = new float[pw * ph];
        var ground = new float[pw * ph];
        for (int z = 0; z < ph; z++)
        for (int x = 0; x < pw; x++)
        {
            int gx = Mathf.Clamp(_x0 - Pad + x, 0, _terrain.Width - 1);
            int gz = Mathf.Clamp(_z0 - Pad + z, 0, _terrain.Depth - 1);
            depth[z * pw + x] = _source.DepthMm(gx, gz);
            ground[z * pw + x] = _terrain.SurfaceHeightCm(gx, gz) / 100f;
        }

        // Smoothed surface height for the chunk plus a 1-cell ring (for normals).
        int sw = nx + 2, sh = nz + 2;
        var surface = new float[sw * sh];
        for (int z = 0; z < sh; z++)
        for (int x = 0; x < sw; x++)
            surface[z * sw + x] = SmoothedSurfaceM(depth, ground, pw, x + 1, z + 1);

        var vertices = new Vector3[nx * nz];
        var normals = new Vector3[nx * nz];
        var colors = new Color[nx * nz];
        var wet = new bool[nx * nz];
        for (int z = 0; z < nz; z++)
        for (int x = 0; x < nx; x++)
        {
            int i = z * nx + x, s = (z + 1) * sw + (x + 1);
            float d = depth[(z + Pad) * pw + (x + Pad)];
            _drawnMm[i] = d;
            wet[i] = d >= WetMm;

            vertices[i] = new Vector3((_x0 + x) * TerrainChunk.CellSizeM, surface[s], (_z0 + z) * TerrainChunk.CellSizeM);
            normals[i] = new Vector3(surface[s - 1] - surface[s + 1], 2f * TerrainChunk.CellSizeM,
                                     surface[s - sw] - surface[s + sw]).Normalized();

            // Fade in from the shoreline so cells crossing the wet threshold don't pop;
            // deeper water reads darker and more opaque.
            float fade = Mathf.Clamp((d - WetMm) / FadeInMm, 0f, 1f);
            float deep = Mathf.Min(d, FullOpacityDepthMm) / FullOpacityDepthMm;
            colors[i] = new Color(WaterColor.R, WaterColor.G, WaterColor.B, fade * (0.35f + 0.45f * deep));
        }

        var indices = new List<int>();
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

    // Average water surface of the wet cells in the 3x3 around (px, pz) in padded coordinates.
    private static float SmoothedSurfaceM(float[] depth, float[] ground, int pw, int px, int pz)
    {
        float sum = 0f;
        int count = 0;
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            int n = (pz + dz) * pw + (px + dx);
            if (depth[n] < WetMm) continue;
            sum += ground[n] + depth[n] / 1000f;
            count++;
        }

        int self = pz * pw + px;
        float tuckedM = ground[self] - DryTuckM;
        if (count == 0) return tuckedM;

        float average = sum / count + SurfaceLiftM;
        // A wet vertex never drops below its own ground (on a slope the downhill neighbours
        // would pull it under); a dry one never rises above its ground (it would float).
        return depth[self] >= WetMm ? Mathf.Max(average, ground[self] + SurfaceLiftM) : Mathf.Min(average, tuckedM);
    }
}
