using System;
using System.Text;
using Godot;
using MineBoss.Sim;

namespace MineBoss.Game.View;

/// <summary>What the HUD shows each frame, gathered by Main so the HUD needs no access to the simulation itself.</summary>
public readonly record struct HudState(
    long Tick,
    int Speed,
    int OpenDigOrders,
    Vector2I? Hovered,
    int TerrainChunksRebuilt,
    int WaterChunksAnimating,
    int ChunkTotal,
    bool StrataColoring);

/// <summary>
/// Read-out and game-speed control. It reads terrain and water through the read-only interfaces and
/// never changes anything itself: speed changes go out as <see cref="SpeedRequested"/>.
/// </summary>
public partial class GameHud : CanvasLayer
{
    private static readonly (string Label, int Speed)[] SpeedOptions =
    {
        ("Pause", 0), ("1x", 1), ("2x", 2), ("3x", 3), ("4x", 4),
    };

    private const string DebugColor = "#ffb347";

    private IReadOnlyTerrain _terrain = null!;
    private IReadOnlyWater _water = null!;
    private LayerPalette _palette = null!;
    private int _debugRadius;
    private int _debugDepthCm;
    private double _cellAreaM2;
    private RichTextLabel _label = null!;
    private Button[] _speedButtons = null!;
    private readonly StringBuilder _text = new();
    private Label _message = null!;
    private double _messageSeconds;
    private int _speed = 1;
    private int _resumeSpeed = 1;

    public event Action<int>? SpeedRequested;

    public void Setup(IReadOnlyTerrain terrain, IReadOnlyWater water, LayerPalette palette, int debugRadius, int debugDepthCm)
    {
        Bind(terrain, water);
        _palette = palette;
        _debugRadius = debugRadius;
        _debugDepthCm = debugDepthCm;

        var root = new VBoxContainer { Position = new Vector2(12, 10) };
        AddChild(root);

        var speedRow = new HBoxContainer();
        speedRow.AddChild(new Label { Text = "Speed:" });
        var group = new ButtonGroup();
        _speedButtons = new Button[SpeedOptions.Length];
        for (int i = 0; i < SpeedOptions.Length; i++)
        {
            int speed = SpeedOptions[i].Speed;
            var button = new Button
            {
                Text = SpeedOptions[i].Label,
                ToggleMode = true,
                ButtonGroup = group,
                // No keyboard focus, or Space would also "click" the last-pressed button.
                FocusMode = Control.FocusModeEnum.None,
            };
            button.Pressed += () => SpeedRequested?.Invoke(speed);
            speedRow.AddChild(button);
            _speedButtons[i] = button;
        }

        root.AddChild(speedRow);

        _label = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.Off,
            CustomMinimumSize = new Vector2(760, 0),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        // Monospace so the layer columns line up; outlined so it reads over bright terrain.
        _label.AddThemeFontOverride("normal_font", new SystemFont { FontNames = new[] { "Consolas", "Courier New", "monospace" } });
        _label.AddThemeFontSizeOverride("normal_font_size", 15);
        _label.AddThemeConstantOverride("outline_size", 5);
        _label.AddThemeColorOverride("font_outline_color", Colors.Black);
        root.AddChild(_label);

        // Save/load results: bottom-left, above everything, fading after a few seconds.
        _message = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        _message.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        _message.OffsetLeft = 12;
        _message.OffsetTop = -44;
        _message.OffsetBottom = -12;
        _message.AddThemeFontSizeOverride("font_size", 20);
        _message.AddThemeConstantOverride("outline_size", 6);
        _message.AddThemeColorOverride("font_outline_color", Colors.Black);
        AddChild(_message);
    }

    /// <summary>Points the read-outs at a world's terrain and water; called again after a load.</summary>
    public void Bind(IReadOnlyTerrain terrain, IReadOnlyWater water)
    {
        _terrain = terrain;
        _water = water;
        _cellAreaM2 = terrain.CellSizeCm * terrain.CellSizeCm / 10_000.0;
    }

    /// <summary>A short message for the player (quick save, quick load), shown for a few seconds.</summary>
    public void ShowMessage(string text, bool error = false)
    {
        _message.Text = text;
        _message.AddThemeColorOverride("font_color", error ? new Color(1f, 0.42f, 0.42f) : new Color(0.75f, 1f, 0.7f));
        _message.Visible = true;
        _messageSeconds = error ? 8 : 3;
    }

    public override void _Process(double delta)
    {
        if (_messageSeconds > 0)
        {
            _messageSeconds -= delta;
            _message.Visible = _messageSeconds > 0;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Space:
                SpeedRequested?.Invoke(_speed == 0 ? _resumeSpeed : 0);
                break;
            case Key.Key1:
                SpeedRequested?.Invoke(1);
                break;
            case Key.Key2:
                SpeedRequested?.Invoke(2);
                break;
            case Key.Key3:
                SpeedRequested?.Invoke(3);
                break;
            case Key.Key4:
                SpeedRequested?.Invoke(4);
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    public void Refresh(in HudState state)
    {
        _speed = state.Speed;
        if (_speed > 0)
        {
            _resumeSpeed = _speed;
        }

        for (int i = 0; i < SpeedOptions.Length; i++)
        {
            _speedButtons[i].SetPressedNoSignal(SpeedOptions[i].Speed == _speed);
        }

        _text.Clear();
        Line("RMB-drag rotate   MMB-drag/WASD pan   Wheel zoom   Space pause   1-4 speed   F6 quick save   F9 quick load");
        Line($"[color={DebugColor}]DEBUG DIG[/color]  LMB: radius {_debugRadius}, {_debugDepthCm} cm, repeats each second while held; " +
             $"debug auto-digger effort. Dev tool, not gameplay.   Open dig orders: {state.OpenDigOrders}");
        Line($"Colour (C): {(state.StrataColoring ? "layer at each point's depth" : "exposed layer per cell")}");
        Line($"Tick {state.Tick} ({state.Tick / (double)Simulation.TicksPerSecond:0.0} game-s)   " +
             $"Chunks rebuilt: terrain {state.TerrainChunksRebuilt}/{state.ChunkTotal} (last dig), " +
             $"water animating {state.WaterChunksAnimating}/{state.ChunkTotal}");
        Line($"Water on map {Cubic(_water.TotalMm),7:0.0} m³   in {Cubic(_water.AddedMm):0} m³   drained {Cubic(_water.DrainedMm):0} m³");

        if (state.Hovered is Vector2I c)
        {
            int exposed = _terrain.ExposedLayer(c.X, c.Y);
            Line();
            Line($"Cell ({c.X}, {c.Y})  surface {_terrain.SurfaceHeightCm(c.X, c.Y) / 100f:0.00} m  " +
                 $"exposed: {Swatch(exposed)} {LayerName(exposed)}");
            Line($"  Water        {_water.DepthMm(c.X, c.Y),6} mm");
            for (int layer = 0; layer < _terrain.LayerCount - 1; layer++)
            {
                Line($"  {Swatch(layer)} {LayerName(layer),-11}{_terrain.ThicknessCm(c.X, c.Y, layer),5} cm");
            }
        }

        Line();
        Line("Removed so far:");
        for (int layer = 0; layer < _terrain.LayerCount - 1; layer++)
        {
            Line($"  {Swatch(layer)} {LayerName(layer),-11}{_terrain.RemovedVolumeCm3(layer) / 1_000_000.0,8:0.00} m³");
        }

        _label.Text = _text.ToString();
    }

    // Water depth is mm over one cell, so volume scales with the cell's area.
    private double Cubic(long mm) => mm * _cellAreaM2 / 1000.0;

    // Content text goes into BBCode; a '[' in a display name must not become markup.
    private string LayerName(int layer) => _palette.Names[layer].Replace("[", "[lb]");

    private string Swatch(int layer) => $"[color=#{_palette.Hex(layer)}]■[/color]";

    // Not AppendLine: on Windows that writes \r\n, which renders as an extra blank line.
    private void Line(string text = "") => _text.Append(text).Append('\n');
}
