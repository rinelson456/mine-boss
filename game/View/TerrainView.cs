using System;
using System.Collections.Generic;
using Godot;
using MineBoss.Sim;

namespace MineBoss.Game.View;

/// <summary>
/// Draws the terrain as chunk meshes, rebuilding only chunks the sim's changed cells touch, and turns
/// held left clicks into debug dig requests. Reads the sim only through IReadOnlyTerrain; it never
/// sends commands itself, it raises <see cref="DigRequested"/> and Main decides what to enqueue.
/// </summary>
public partial class TerrainView : Node3D
{
    // Up to 9 layers: 8 boundaries in two RGBA textures (see TerrainStrata.gdshader).
    public const int MaxLayers = 9;

    // How often a held button re-sends the dig. Matched to how long one dig takes at 1x (about 1 s),
    // so holding digs steadily instead of queueing up work that carries on long after release.
    private const double DigRepeatSeconds = 1.0;

    private IReadOnlyTerrain _terrain = null!;
    private Camera3D _camera = null!;
    private TerrainChunk[,] _chunks = null!;
    private MeshInstance3D _cursor = null!;
    private ShaderMaterial _material = null!;
    private float _cellSizeM;

    private readonly HashSet<TerrainChunk> _dirty = new();
    private bool _digHeld;
    private double _digRepeatTimer;
    private Vector2? _mouseOverride;

    /// <summary>Raised with the cell to dig when the debug dig button is pressed or held.</summary>
    public event Action<Vector2I>? DigRequested;

    public Vector2I? Hovered { get; private set; }

    public int LastChunksRebuilt { get; private set; }

    public int ChunkTotal => _chunks.Length;

    /// <summary>True: colour by the layer at each point's depth. False: the exposed layer per cell. Key C toggles.</summary>
    public bool StrataColoring { get; private set; } = true;

    public void Setup(IReadOnlyTerrain terrain, LayerPalette palette, Camera3D camera)
    {
        if (terrain.LayerCount > MaxLayers)
        {
            throw new InvalidOperationException($"The terrain view draws at most {MaxLayers} layers; content has {terrain.LayerCount}.");
        }

        _terrain = terrain;
        _camera = camera;
        _cellSizeM = terrain.CellSizeCm / 100f;

        var colors = new Vector4[MaxLayers];
        for (int i = 0; i < palette.Count; i++)
        {
            colors[i] = new Vector4(palette[i].R, palette[i].G, palette[i].B, 1f);
        }

        (ImageTexture topsA, ImageTexture topsB) = BuildLayerTopsTextures(terrain);
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://View/TerrainStrata.gdshader") };
        _material.SetShaderParameter("tops_a", topsA);
        _material.SetShaderParameter("tops_b", topsB);
        _material.SetShaderParameter("layer_count", terrain.LayerCount);
        _material.SetShaderParameter("cell_size_m", _cellSizeM);
        _material.SetShaderParameter("layer_colors", colors);
        _material.SetShaderParameter("strata_mode", StrataColoring);

        _chunks = new TerrainChunk[ChunkMath.ChunkCount(terrain.Width), ChunkMath.ChunkCount(terrain.Depth)];
        for (int cz = 0; cz < _chunks.GetLength(1); cz++)
        {
            for (int cx = 0; cx < _chunks.GetLength(0); cx++)
            {
                var chunk = new TerrainChunk();
                AddChild(chunk);
                chunk.Setup(
                    terrain,
                    palette,
                    ChunkMath.FirstVertex(cx),
                    ChunkMath.FirstVertex(cz),
                    ChunkMath.LastVertex(cx, terrain.Width),
                    ChunkMath.LastVertex(cz, terrain.Depth),
                    _material);
                _chunks[cx, cz] = chunk;
            }
        }

        _cursor = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.35f, Height = 0.7f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(1f, 0.15f, 0.1f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                NoDepthTest = true,
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(_cursor);
    }

    /// <summary>Debug overlay: colour the ground by water depth from <paramref name="depthMetres"/>, or null to turn it off.</summary>
    public void SetWaterHeatmap(Texture2D? depthMetres, float maxMetres)
    {
        _material.SetShaderParameter("heatmap_mode", depthMetres is not null);
        _material.SetShaderParameter("water_depth_m", depthMetres!);
        _material.SetShaderParameter("heatmap_max_m", maxMetres);
    }

    public void SetStrataColoring(bool on)
    {
        StrataColoring = on;
        _material.SetShaderParameter("strata_mode", on);
    }

    /// <summary>Called after every sim tick with the cells it changed (TER-05). Marks chunks; rebuilding waits for the frame.</summary>
    public void OnTick(IReadOnlyList<int> changedCells)
    {
        int width = _terrain.Width;
        foreach (int cell in changedCells)
        {
            int x = cell % width;
            int z = cell / width;
            // Normals read one cell beyond the edit, so neighbours' shading changes too.
            (int firstX, int lastX) = ChunkMath.ChunksTouching(x - 1, x + 1, _chunks.GetLength(0));
            (int firstZ, int lastZ) = ChunkMath.ChunksTouching(z - 1, z + 1, _chunks.GetLength(1));
            for (int cz = firstZ; cz <= lastZ; cz++)
            {
                for (int cx = firstX; cx <= lastX; cx++)
                {
                    _dirty.Add(_chunks[cx, cz]);
                }
            }
        }
    }

    /// <summary>
    /// Rebuilds the chunks marked since the last frame, once each, however many ticks ran this frame.
    /// </summary>
    public void RebuildDirty()
    {
        if (_dirty.Count == 0)
        {
            return;
        }

        foreach (TerrainChunk chunk in _dirty)
        {
            chunk.Rebuild();
        }

        LastChunksRebuilt = _dirty.Count;
        _dirty.Clear();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.C })
        {
            SetStrataColoring(!StrataColoring);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_mouseOverride.HasValue)
        {
            return; // scripted hold in progress; ignore the real mouse
        }

        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        {
            SetDigHeld(button.Pressed);
        }
    }

    /// <summary>--dig-benchmark: hold dig at a screen position, through the same hover/pick/repeat path as the mouse.</summary>
    public void BeginScriptedHold(Vector2 screenPosition)
    {
        _mouseOverride = screenPosition;
        SetDigHeld(true);
    }

    public void EndScriptedHold()
    {
        SetDigHeld(false);
        _mouseOverride = null;
    }

    public override void _Process(double delta)
    {
        using (FrameProfiler.Measure(ProfileSection.Picking))
        {
            UpdateHover();
        }

        if (_digHeld)
        {
            _digRepeatTimer += delta;
            if (_digRepeatTimer >= DigRepeatSeconds)
            {
                _digRepeatTimer -= DigRepeatSeconds;
                RequestDig();
            }
        }
    }

    public Vector3 CellToWorld(int x, int z) => new(x * _cellSizeM, _terrain.SurfaceHeightCm(x, z) / 100f, z * _cellSizeM);

    private void SetDigHeld(bool held)
    {
        _digHeld = held;
        if (!held)
        {
            return;
        }

        UpdateHover();
        RequestDig();
        _digRepeatTimer = 0;
    }

    private void RequestDig()
    {
        if (Hovered is Vector2I cell)
        {
            DigRequested?.Invoke(cell);
        }
    }

    private void UpdateHover()
    {
        Hovered = PickCell(_mouseOverride ?? GetViewport().GetMousePosition());
        _cursor.Visible = Hovered.HasValue;
        if (Hovered is Vector2I c)
        {
            _cursor.Position = CellToWorld(c.X, c.Y) + new Vector3(0, 0.2f, 0);
        }
    }

    // Must run before any dig: records each cell's ORIGINAL layer tops, which stay valid because digging
    // only removes material from the top of a column.
    private static (ImageTexture A, ImageTexture B) BuildLayerTopsTextures(IReadOnlyTerrain terrain)
    {
        var a = Image.CreateEmpty(terrain.Width, terrain.Depth, false, Image.Format.Rgbaf);
        var b = Image.CreateEmpty(terrain.Width, terrain.Depth, false, Image.Format.Rgbaf);
        Span<float> tops = stackalloc float[MaxLayers - 1];
        int bottom = terrain.LayerCount - 1;
        for (int z = 0; z < terrain.Depth; z++)
        {
            for (int x = 0; x < terrain.Width; x++)
            {
                tops.Fill(float.MinValue);
                // Top of layer i = bedrock top + every layer from i down to just above bedrock.
                int top = terrain.BedrockTopCm(x, z);
                for (int layer = bottom; layer >= 1; layer--)
                {
                    if (layer < bottom)
                    {
                        top += terrain.ThicknessCm(x, z, layer);
                    }

                    tops[layer - 1] = top / 100f;
                }

                a.SetPixel(x, z, new Color(tops[0], tops[1], tops[2], tops[3]));
                b.SetPixel(x, z, new Color(tops[4], tops[5], tops[6], tops[7]));
            }
        }

        return (ImageTexture.CreateFromImage(a), ImageTexture.CreateFromImage(b));
    }

    // Marches the mouse ray over the height grid instead of using physics colliders, so digging never
    // has to rebuild collision shapes. Picks the ground, not the water.
    private Vector2I? PickCell(Vector2 mouse)
    {
        Vector3 from = _camera.ProjectRayOrigin(mouse);
        Vector3 dir = _camera.ProjectRayNormal(mouse);
        const float step = 0.25f;
        const float maxDistance = 1500f;

        for (float t = 0; t < maxDistance; t += step)
        {
            Vector3 p = from + dir * t;
            if (!InsideMap(p) || p.Y > SurfaceAt(p.X, p.Z))
            {
                continue;
            }

            // Crossed the surface between t - step and t: bisect for a precise hit.
            float lo = Mathf.Max(0, t - step);
            float hi = t;
            for (int i = 0; i < 10; i++)
            {
                float mid = (lo + hi) * 0.5f;
                Vector3 m = from + dir * mid;
                if (InsideMap(m) && m.Y <= SurfaceAt(m.X, m.Z))
                {
                    hi = mid;
                }
                else
                {
                    lo = mid;
                }
            }

            Vector3 hit = from + dir * hi;
            return new Vector2I(
                Mathf.Clamp(Mathf.RoundToInt(hit.X / _cellSizeM), 0, _terrain.Width - 1),
                Mathf.Clamp(Mathf.RoundToInt(hit.Z / _cellSizeM), 0, _terrain.Depth - 1));
        }

        return null;
    }

    private bool InsideMap(Vector3 p) =>
        p.X >= 0 && p.Z >= 0 && p.X <= (_terrain.Width - 1) * _cellSizeM && p.Z <= (_terrain.Depth - 1) * _cellSizeM;

    // Bilinear over cell-centre heights, close to what the mesh triangles show.
    private float SurfaceAt(float worldX, float worldZ)
    {
        float gx = worldX / _cellSizeM;
        float gz = worldZ / _cellSizeM;
        int x0 = Mathf.Clamp((int)gx, 0, _terrain.Width - 2);
        int z0 = Mathf.Clamp((int)gz, 0, _terrain.Depth - 2);
        float fx = gx - x0;
        float fz = gz - z0;

        float h00 = _terrain.SurfaceHeightCm(x0, z0);
        float h10 = _terrain.SurfaceHeightCm(x0 + 1, z0);
        float h01 = _terrain.SurfaceHeightCm(x0, z0 + 1);
        float h11 = _terrain.SurfaceHeightCm(x0 + 1, z0 + 1);
        float near = Mathf.Lerp(h00, h10, fx);
        float far = Mathf.Lerp(h01, h11, fx);
        return Mathf.Lerp(near, far, fz) / 100f;
    }
}
