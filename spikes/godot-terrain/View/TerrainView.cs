using System.Collections.Generic;
using Godot;
using GodotTerrain.Sim;

namespace GodotTerrain.View;

// Draws the terrain as chunk meshes and turns clicks into dig commands.
// Reads sim state through IReadOnlyTerrain only; the sole way it affects the sim is Enqueue.
public partial class TerrainView : Node3D
{
    private const int DigRadiusCells = 1;
    private const int DigDepthCm = 50;
    private const double DigRepeatSeconds = 0.25;

    private Simulation _sim = null!;
    private IReadOnlyTerrain _terrain = null!;
    private Camera3D _camera = null!;
    private TerrainChunk[,] _chunks = null!;
    private MeshInstance3D _cursor = null!;

    private readonly HashSet<TerrainChunk> _dirty = new();
    private bool _digHeld;
    private double _digRepeatTimer;
    private Vector2? _mouseOverride;

    private ShaderMaterial _material = null!;

    public Vector2I? Hovered { get; private set; }
    public int LastChunksRebuilt { get; private set; }
    public int ChunkTotal => _chunks.Length;

    /// True: colour by the layer at each point's depth. False: the exposed layer per cell. Key C toggles.
    public bool StrataColoring { get; private set; } = true;

    public void SetStrataColoring(bool on)
    {
        StrataColoring = on;
        _material.SetShaderParameter("strata_mode", on);
    }

    // Must run before any dig: it records each cell's ORIGINAL layer tops, which stay valid
    // afterwards because digging only removes material from the top of a column.
    private static ImageTexture BuildLayerTopsTexture(IReadOnlyTerrain terrain)
    {
        var image = Image.CreateEmpty(terrain.Width, terrain.Depth, false, Image.Format.Rgbaf);
        for (int z = 0; z < terrain.Depth; z++)
        for (int x = 0; x < terrain.Width; x++)
        {
            int topsoil = terrain.ThicknessCm(x, z, Layer.Topsoil);
            int overburden = terrain.ThicknessCm(x, z, Layer.Overburden);
            int gravel = terrain.ThicknessCm(x, z, Layer.Gravel);
            int pay = terrain.ThicknessCm(x, z, Layer.PayStreak);
            int bedrockTop = terrain.SurfaceHeightCm(x, z) - topsoil - overburden - gravel - pay;
            image.SetPixel(x, z, new Color(
                bedrockTop / 100f,
                (bedrockTop + pay) / 100f,
                (bedrockTop + pay + gravel) / 100f,
                (bedrockTop + pay + gravel + overburden) / 100f));
        }
        return ImageTexture.CreateFromImage(image);
    }

    public void Setup(Simulation sim, Camera3D camera)
    {
        _sim = sim;
        _terrain = sim.Terrain;
        _camera = camera;

        // The shader disables culling too: a spike safety net in case winding is ever flipped.
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://View/TerrainStrata.gdshader") };
        _material.SetShaderParameter("layer_tops", BuildLayerTopsTexture(_terrain));
        _material.SetShaderParameter("cell_size_m", TerrainChunk.CellSizeM);
        _material.SetShaderParameter("layer_colors", LayerColors.AllAsVectors());
        _material.SetShaderParameter("strata_mode", StrataColoring);
        var material = _material;

        _chunks = new TerrainChunk[ChunkMath.ChunkCount(_terrain.Width), ChunkMath.ChunkCount(_terrain.Depth)];
        for (int cz = 0; cz < _chunks.GetLength(1); cz++)
        for (int cx = 0; cx < _chunks.GetLength(0); cx++)
        {
            var chunk = new TerrainChunk();
            AddChild(chunk);
            chunk.Setup(_terrain,
                ChunkMath.FirstVertex(cx), ChunkMath.FirstVertex(cz),
                ChunkMath.LastVertex(cx, _terrain.Width), ChunkMath.LastVertex(cz, _terrain.Depth),
                material);
            _chunks[cx, cz] = chunk;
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

    /// Called by the tick loop with the regions the sim changed this tick (TER-05).
    public void OnTerrainChanged(IReadOnlyList<CellRect> changed)
    {
        if (changed.Count == 0) return;

        foreach (var rect in changed)
        {
            // Normals read one cell beyond the edit, so neighbours' shading changes too.
            var (firstX, lastX) = ChunkMath.ChunksTouching(rect.MinX - 1, rect.MaxX + 1, _chunks.GetLength(0));
            var (firstZ, lastZ) = ChunkMath.ChunksTouching(rect.MinZ - 1, rect.MaxZ + 1, _chunks.GetLength(1));
            for (int cz = firstZ; cz <= lastZ; cz++)
            for (int cx = firstX; cx <= lastX; cx++)
                _dirty.Add(_chunks[cx, cz]);
        }

        foreach (var chunk in _dirty) chunk.Rebuild();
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

        if (_mouseOverride.HasValue) return; // scripted hold in progress; ignore the real mouse
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
            SetDigHeld(button.Pressed);
    }

    /// --dig-benchmark: hold the dig button at a fixed screen position, through the same
    /// hover/pick/repeat path as a real mouse.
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

    private void SetDigHeld(bool held)
    {
        _digHeld = held;
        if (!held) return;
        UpdateHover();
        QueueDig();
        _digRepeatTimer = 0;
    }

    public override void _Process(double delta)
    {
        using (FrameProfiler.Measure(ProfileSection.Picking))
            UpdateHover();

        if (_digHeld)
        {
            _digRepeatTimer += delta;
            if (_digRepeatTimer >= DigRepeatSeconds)
            {
                _digRepeatTimer -= DigRepeatSeconds;
                QueueDig();
            }
        }
    }

    private void QueueDig()
    {
        if (Hovered is { } cell)
            _sim.Enqueue(new DigCommand(cell.X, cell.Y, DigRadiusCells, DigDepthCm));
    }

    private void UpdateHover()
    {
        Hovered = PickCell(_mouseOverride ?? GetViewport().GetMousePosition());
        _cursor.Visible = Hovered.HasValue;
        if (Hovered is { } c)
            _cursor.Position = new Vector3(c.X * TerrainChunk.CellSizeM,
                _terrain.SurfaceHeightCm(c.X, c.Y) / 100f + 0.2f, c.Y * TerrainChunk.CellSizeM);
    }

    // Marches the mouse ray over the height grid instead of using physics colliders,
    // so digging never has to rebuild collision shapes. Picks the ground, not the water.
    private Vector2I? PickCell(Vector2 mouse)
    {
        Vector3 from = _camera.ProjectRayOrigin(mouse);
        Vector3 dir = _camera.ProjectRayNormal(mouse);
        const float step = 0.25f, maxDistance = 1500f;

        for (float t = 0; t < maxDistance; t += step)
        {
            Vector3 p = from + dir * t;
            if (!InsideMap(p) || p.Y > SurfaceAt(p.X, p.Z)) continue;

            // Crossed the surface between t - step and t: bisect for a precise hit.
            float lo = Mathf.Max(0, t - step), hi = t;
            for (int i = 0; i < 10; i++)
            {
                float mid = (lo + hi) * 0.5f;
                Vector3 m = from + dir * mid;
                if (InsideMap(m) && m.Y <= SurfaceAt(m.X, m.Z)) hi = mid; else lo = mid;
            }

            Vector3 hit = from + dir * hi;
            return new Vector2I(
                Mathf.Clamp(Mathf.RoundToInt(hit.X / TerrainChunk.CellSizeM), 0, _terrain.Width - 1),
                Mathf.Clamp(Mathf.RoundToInt(hit.Z / TerrainChunk.CellSizeM), 0, _terrain.Depth - 1));
        }

        return null;
    }

    private bool InsideMap(Vector3 p) =>
        p.X >= 0 && p.Z >= 0 &&
        p.X <= (_terrain.Width - 1) * TerrainChunk.CellSizeM &&
        p.Z <= (_terrain.Depth - 1) * TerrainChunk.CellSizeM;

    // Bilinear over cell-centre heights, matching what the mesh triangles roughly show.
    private float SurfaceAt(float worldX, float worldZ)
    {
        float gx = worldX / TerrainChunk.CellSizeM, gz = worldZ / TerrainChunk.CellSizeM;
        int x0 = Mathf.Clamp((int)gx, 0, _terrain.Width - 2);
        int z0 = Mathf.Clamp((int)gz, 0, _terrain.Depth - 2);
        float fx = gx - x0, fz = gz - z0;

        float h00 = _terrain.SurfaceHeightCm(x0, z0), h10 = _terrain.SurfaceHeightCm(x0 + 1, z0);
        float h01 = _terrain.SurfaceHeightCm(x0, z0 + 1), h11 = _terrain.SurfaceHeightCm(x0 + 1, z0 + 1);
        float near = Mathf.Lerp(h00, h10, fx), far = Mathf.Lerp(h01, h11, fx);
        return Mathf.Lerp(near, far, fz) / 100f;
    }
}
