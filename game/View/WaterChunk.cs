using Godot;
using MineBoss.Sim;

namespace MineBoss.Game.View;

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
    private float _cellSizeM;
    private int _x0, _z0, _x1, _z1;  // inclusive vertex range, same as the terrain chunk
    private float[] _drawnMm = null!; // depths as last drawn, to catch slow drift
    private readonly ArrayMesh _mesh = new();

    // Scratch and mesh buffers, allocated once in Setup: active chunks rebuild every frame,
    // and fresh arrays each time kept the garbage collector busy.
    private float[] _depth = null!, _ground = null!; // padded by Pad on every side
    private float[] _surface = null!;                // padded by 1, for normals
    private Vector3[] _vertices = null!, _normals = null!;
    private Color[] _colors = null!;
    private bool[] _wet = null!;
    private int[] _indices = null!;                  // fixed size; unused tail is degenerate triangles
    private readonly Godot.Collections.Array _arrays = new();
    // Passed explicitly: left out, Godot's C# binding allocates a new (finalizable) Array and
    // Dictionary on every call, and those made each garbage collection far more expensive.
    private static readonly Godot.Collections.Array<Godot.Collections.Array> NoBlendShapes = new();
    private static readonly Godot.Collections.Dictionary NoLods = new();

    // A Variant holding packed-array data carries a finalizable disposer. Left to the GC, a few
    // dozen of those per frame made each collection pause 10-26 ms; disposing right away
    // frees the native copy now and skips finalization. The Godot array keeps its own copy.
    private void SetArray(Mesh.ArrayType slot, Variant value)
    {
        using (value) _arrays[(int)slot] = value;
    }

    private int Nx => _x1 - _x0 + 1;
    private int Nz => _z1 - _z0 + 1;

    public void Setup(IReadOnlyTerrain terrain, WaterView source, int x0, int z0, int x1, int z1, Material material)
    {
        _terrain = terrain;
        _source = source;
        _cellSizeM = terrain.CellSizeCm / 100f;
        (_x0, _z0, _x1, _z1) = (x0, z0, x1, z1);
        int nx = Nx, nz = Nz;
        _drawnMm = new float[nx * nz];
        _depth = new float[(nx + 2 * Pad) * (nz + 2 * Pad)];
        _ground = new float[(nx + 2 * Pad) * (nz + 2 * Pad)];
        _surface = new float[(nx + 2) * (nz + 2)];
        _vertices = new Vector3[nx * nz];
        _normals = new Vector3[nx * nz];
        _colors = new Color[nx * nz];
        _wet = new bool[nx * nz];
        _indices = new int[(nx - 1) * (nz - 1) * 6];
        _arrays.Resize((int)Mesh.ArrayType.Max);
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
        var depth = _depth;
        var ground = _ground;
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
        var surface = _surface;
        for (int z = 0; z < sh; z++)
        for (int x = 0; x < sw; x++)
            surface[z * sw + x] = SmoothedSurfaceM(depth, ground, pw, x + 1, z + 1);

        var vertices = _vertices;
        var normals = _normals;
        var colors = _colors;
        var wet = _wet;
        for (int z = 0; z < nz; z++)
        for (int x = 0; x < nx; x++)
        {
            int i = z * nx + x, s = (z + 1) * sw + (x + 1);
            float d = depth[(z + Pad) * pw + (x + Pad)];
            _drawnMm[i] = d;
            wet[i] = d >= WetMm;

            vertices[i] = new Vector3((_x0 + x) * _cellSizeM, surface[s], (_z0 + z) * _cellSizeM);
            normals[i] = new Vector3(surface[s - 1] - surface[s + 1], 2f * _cellSizeM,
                                     surface[s - sw] - surface[s + sw]).Normalized();

            // Fade in from the shoreline so cells crossing the wet threshold don't pop;
            // deeper water reads darker and more opaque.
            float fade = Mathf.Clamp((d - WetMm) / FadeInMm, 0f, 1f);
            float deep = Mathf.Min(d, FullOpacityDepthMm) / FullOpacityDepthMm;
            colors[i] = new Color(WaterColor.R, WaterColor.G, WaterColor.B, fade * (0.35f + 0.45f * deep));
        }

        var indices = _indices;
        int k = 0;
        for (int z = 0; z < nz - 1; z++)
        for (int x = 0; x < nx - 1; x++)
        {
            int a = z * nx + x, b = a + 1, c = a + nx, d = c + 1;
            if (!(wet[a] || wet[b] || wet[c] || wet[d])) continue;
            indices[k++] = a; indices[k++] = b; indices[k++] = c;
            indices[k++] = b; indices[k++] = d; indices[k++] = c;
        }

        _mesh.ClearSurfaces();
        if (k == 0) return; // dry chunk: no surface at all

        // Zero-area triangles fill the unused tail so the buffer never has to be resized.
        System.Array.Clear(indices, k, indices.Length - k);

        SetArray(Mesh.ArrayType.Vertex, Variant.CreateFrom(vertices));
        SetArray(Mesh.ArrayType.Normal, Variant.CreateFrom(normals));
        SetArray(Mesh.ArrayType.Color, Variant.CreateFrom(colors));
        SetArray(Mesh.ArrayType.Index, Variant.CreateFrom(indices));
        _mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, _arrays, NoBlendShapes, NoLods);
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
