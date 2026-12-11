using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Godot;
using MineBoss.Sim;

namespace MineBoss.Game.View;

/// <summary>
/// Per-frame values the overlay can't read through the read-only interfaces, gathered by Main.
/// <see cref="QuietFrame"/>: no sim tick ran this frame, so there is room for the overlay's per-tick redraw.
/// </summary>
public readonly record struct OverlayState(long Tick, ulong StateHash, long HashTick, bool QuietFrame);

/// <summary>
/// Debug overlay (DEV-01), toggled with F3: a readout of the cell under the cursor (layer depths, water
/// depth and the four pipe flows), open dig orders outlined with their remaining depth, the tick and state
/// hash, a water-depth heatmap (H) and a placeholder toggle for hidden gold (G). Reads the sim only through
/// the read-only interfaces; nothing here can change sim state.
/// </summary>
public partial class DebugOverlay : Node3D
{
    /// <summary>Labels beyond this many orders would cost more than they tell; the panel gives the total.</summary>
    public const int MaxOrderLabels = 64;

    // Depth at which the heatmap reaches red. Pits by the creek fill to about 2 m.
    private const float HeatmapMaxMetres = 2f;

    // Redraws wait for a frame with no sim tick: frames that tick (and rebuild terrain chunks) are the
    // expensive ones, and the first dig frame is already near the budget without the overlay.
    // Never more stale than this many frames, though.
    private const int MaxDeferredFrames = 15;
    private int _deferredFrames;

    private static readonly Color OrderColor = new(1f, 0.6f, 0.15f);
    private static readonly string[] PipeNames = { "+x", "-x", "+z", "-z" };

    private IReadOnlyTerrain _terrain = null!;
    private IReadOnlyWater _water = null!;
    private IReadOnlyDigOrders _digOrders = null!;
    private TerrainView _terrainView = null!;
    private WaterView _waterView = null!;
    private LayerPalette _palette = null!;

    private CanvasLayer _panelLayer = null!;
    private RichTextLabel _panel = null!;
    private ImmediateMesh _outlines = null!;
    private readonly List<Label3D> _labels = new();
    private readonly List<DigOrderInfo> _orders = new();
    private readonly StringBuilder _text = new();

    private Image _heatmapImage = null!;
    private ImageTexture _heatmapTexture = null!;
    private byte[] _heatmapBytes = Array.Empty<byte>();

    private long _drawnTick = -1;

    // Frames left drawing a throwaway label and outline in front of the camera. The first frame that shows
    // a Label3D or the outline material pays for pipeline setup and glyph rasterising (a 25-140 ms stall in
    // --dig-benchmark); paying it when the overlay opens keeps it off the first dig.
    private const int WarmUpFrames = 3;
    private int _warmUp = WarmUpFrames;

    public bool Shown { get; private set; }

    public bool Heatmap { get; private set; }

    /// <summary>Placeholder until hidden gold exists (GEO-01, milestone 4): the toggle works, the layer is empty.</summary>
    public bool GoldLayer { get; private set; }

    public void Setup(LayerPalette palette)
    {
        _palette = palette;

        _panelLayer = new CanvasLayer { Layer = 2, Visible = false };
        AddChild(_panelLayer);
        _panel = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.Off,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(470, 0),
        };
        // Bottom right, growing upwards: the HUD's long lines take the top of the screen.
        _panel.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        _panel.GrowHorizontal = Control.GrowDirection.Begin;
        _panel.GrowVertical = Control.GrowDirection.Begin;
        _panel.OffsetLeft = -482;
        _panel.OffsetRight = -12;
        _panel.OffsetTop = -12;
        _panel.OffsetBottom = -12;
        _panel.AddThemeFontOverride("normal_font", new SystemFont { FontNames = new[] { "Consolas", "Courier New", "monospace" } });
        _panel.AddThemeFontSizeOverride("normal_font_size", 15);
        _panel.AddThemeConstantOverride("outline_size", 5);
        _panel.AddThemeColorOverride("font_outline_color", Colors.Black);
        _panelLayer.AddChild(_panel);

        _outlines = new ImmediateMesh();
        AddChild(new MeshInstance3D
        {
            Mesh = _outlines,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true,
                NoDepthTest = true,
            },
        });

        for (int i = 0; i < MaxOrderLabels; i++)
        {
            var label = new Label3D
            {
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = true,
                FixedSize = true,
                PixelSize = 0.0012f,
                FontSize = 28,
                OutlineSize = 8,
                Modulate = OrderColor,
                Visible = false,
            };
            AddChild(label);
            _labels.Add(label);
        }

        Visible = false;
    }

    /// <summary>Points the overlay at a world's read-only state and views; called again after a load.</summary>
    public void Bind(IReadOnlyTerrain terrain, IReadOnlyWater water, IReadOnlyDigOrders digOrders, TerrainView terrainView, WaterView waterView)
    {
        _terrain = terrain;
        _water = water;
        _digOrders = digOrders;
        _terrainView = terrainView;
        _waterView = waterView;

        _heatmapBytes = new byte[terrain.Width * terrain.Depth * sizeof(float)];
        _heatmapImage = Image.CreateFromData(terrain.Width, terrain.Depth, false, Image.Format.Rf, _heatmapBytes);
        _heatmapTexture = ImageTexture.CreateFromImage(_heatmapImage);
        _drawnTick = -1;
        ApplyHeatmap();
    }

    public void SetShown(bool shown)
    {
        Shown = shown;
        Visible = shown;
        _panelLayer.Visible = shown;
        _drawnTick = -1;
        ApplyHeatmap();
    }

    public void SetHeatmap(bool on)
    {
        Heatmap = on;
        _drawnTick = -1;
        ApplyHeatmap();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.F3:
                SetShown(!Shown);
                break;
            case Key.H when Shown:
                SetHeatmap(!Heatmap);
                break;
            case Key.G when Shown:
                GoldLayer = !GoldLayer;
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    public void Refresh(in OverlayState state)
    {
        if (!Shown)
        {
            return;
        }

        if (_warmUp > 0)
        {
            DrawWarmUp();
            if (--_warmUp == 0)
            {
                _drawnTick = -1; // replace the throwaway drawing with the real orders
            }
        }
        // Orders, outlines and the heatmap only change when a tick runs.
        else if (state.Tick != _drawnTick && (state.QuietFrame || ++_deferredFrames >= MaxDeferredFrames))
        {
            _deferredFrames = 0;
            _drawnTick = state.Tick;
            _digOrders.CopyTo(_orders);
            DrawOrders();
            if (Heatmap)
            {
                UpdateHeatmap();
            }
        }

        WritePanel(state);
    }

    private void ApplyHeatmap()
    {
        if (_terrainView is null || !IsInstanceValid(_terrainView))
        {
            return;
        }

        bool on = Shown && Heatmap;
        if (on)
        {
            UpdateHeatmap();
        }

        _terrainView.SetWaterHeatmap(on ? _heatmapTexture : null, HeatmapMaxMetres);
        // The water surface would hide the heatmap under it.
        _waterView.Visible = !on;
    }

    private void UpdateHeatmap()
    {
        Span<float> depths = MemoryMarshal.Cast<byte, float>(_heatmapBytes.AsSpan());
        int width = _terrain.Width;
        for (int z = 0; z < _terrain.Depth; z++)
        {
            for (int x = 0; x < width; x++)
            {
                depths[z * width + x] = _water.DepthMm(x, z) / 1000f;
            }
        }

        _heatmapImage.SetData(width, _terrain.Depth, false, Image.Format.Rf, _heatmapBytes);
        _heatmapTexture.Update(_heatmapImage);
    }

    private void DrawOrders()
    {
        _outlines.ClearSurfaces();
        if (_orders.Count > 0)
        {
            float half = _terrain.CellSizeCm / 200f * 0.9f;
            _outlines.SurfaceBegin(Mesh.PrimitiveType.Lines);
            _outlines.SurfaceSetColor(OrderColor);
            foreach (DigOrderInfo order in _orders)
            {
                Vector3 c = _terrainView.CellToWorld(order.X, order.Z) + new Vector3(0, 0.08f, 0);
                Vector3 a = c + new Vector3(-half, 0, -half);
                Vector3 b = c + new Vector3(half, 0, -half);
                Vector3 d = c + new Vector3(half, 0, half);
                Vector3 e = c + new Vector3(-half, 0, half);
                Segment(a, b);
                Segment(b, d);
                Segment(d, e);
                Segment(e, a);
            }

            _outlines.SurfaceEnd();
        }

        for (int i = 0; i < _labels.Count; i++)
        {
            Label3D label = _labels[i];
            label.Visible = i < _orders.Count;
            if (label.Visible)
            {
                DigOrderInfo order = _orders[i];
                label.Text = $"{order.RemainingCm} cm";
                label.Position = _terrainView.CellToWorld(order.X, order.Z) + new Vector3(0, 0.7f, 0);
            }
        }
    }

    private void DrawWarmUp()
    {
        Camera3D? camera = GetViewport().GetCamera3D();
        if (camera is null)
        {
            return;
        }

        Vector3 spot = camera.GlobalPosition - camera.GlobalBasis.Z * 4f;
        _outlines.ClearSurfaces();
        _outlines.SurfaceBegin(Mesh.PrimitiveType.Lines);
        _outlines.SurfaceSetColor(OrderColor);
        Segment(spot, spot + new Vector3(0.01f, 0, 0));
        _outlines.SurfaceEnd();

        // Every label, not just one: each Label3D sets up its own mesh the first time it is drawn.
        foreach (Label3D label in _labels)
        {
            label.Visible = true;
            label.Text = "0123456789 cm -";
            label.Position = spot;
        }
    }

    private void Segment(Vector3 from, Vector3 to)
    {
        _outlines.SurfaceAddVertex(from);
        _outlines.SurfaceAddVertex(to);
    }

    private void WritePanel(in OverlayState state)
    {
        _text.Clear();
        Line("[b]DEBUG OVERLAY[/b] (F3)");
        Line($"H water heatmap: {OnOff(Heatmap)}   G hidden gold: {OnOff(GoldLayer)}");
        Line($"Tick {state.Tick}   hash {state.StateHash:X16}{(state.HashTick != state.Tick ? $" (tick {state.HashTick})" : "")}");
        string labelled = _orders.Count > MaxOrderLabels ? $" (labels on first {MaxOrderLabels})" : "";
        Line($"Open dig orders: {_orders.Count}{labelled}");
        if (GoldLayer)
        {
            Line("[color=#ffd54a]Hidden gold: not simulated yet (GEO-01, milestone 4)[/color]");
        }

        if (_terrainView.Hovered is Vector2I c)
        {
            int surface = _terrain.SurfaceHeightCm(c.X, c.Y);
            Line();
            Line($"Cell ({c.X}, {c.Y})   surface {surface / 100f:0.00} m");
            Line("  layer          top    bottom  (cm below surface)");
            int depth = 0;
            for (int layer = 0; layer < _terrain.LayerCount - 1; layer++)
            {
                int thickness = _terrain.ThicknessCm(c.X, c.Y, layer);
                string range = thickness > 0 ? $"{depth,6} {depth + thickness,8}" : "     -   (none)";
                Line($"  {Swatch(layer)} {LayerName(layer),-11}{range}");
                depth += thickness;
            }

            int bottom = _terrain.LayerCount - 1;
            Line($"  {Swatch(bottom)} {LayerName(bottom),-11}{surface - _terrain.BedrockTopCm(c.X, c.Y),6}        -");
            Line($"  water depth {_water.DepthMm(c.X, c.Y)} mm");
            var flows = new StringBuilder("  pipe flow (mm/tick)");
            for (int pipe = 0; pipe < PipeNames.Length; pipe++)
            {
                flows.Append($"  {PipeNames[pipe]} {_water.FlowMm(c.X, c.Y, (WaterPipe)pipe)}");
            }

            Line(flows.ToString());
        }

        _panel.Text = _text.ToString();
    }

    private static string OnOff(bool on) => on ? "[color=#7dff7a]on[/color]" : "off";

    private string LayerName(int layer) => _palette.Names[layer].Replace("[", "[lb]");

    private string Swatch(int layer) => $"[color=#{_palette.Hex(layer)}]■[/color]";

    private void Line(string text = "") => _text.Append(text).Append('\n');
}
