using System;
using System.Text;
using Godot;
using GodotTerrain.Sim;

namespace GodotTerrain.View;

// Info readout plus the spike-only water speed control. The HUD never touches the sim:
// it raises WaterSpeedRequested and Main turns that into a command.
public partial class TerrainHud : CanvasLayer
{
    private static readonly (string Label, int Steps)[] SpeedOptions =
        { ("Pause", 0), ("1x", 1), ("2x", 2), ("4x", 4) };

    private Label _label = null!;
    private Button[] _speedButtons = null!;
    private readonly StringBuilder _text = new();
    private int _currentSteps = 1;
    private int _resumeSteps = 1;

    public event Action<int> WaterSpeedRequested;

    public void Setup()
    {
        var root = new VBoxContainer { Position = new Vector2(12, 10) };
        AddChild(root);

        var speedRow = new HBoxContainer();
        speedRow.AddChild(new Label { Text = "Water:" });
        var group = new ButtonGroup();
        _speedButtons = new Button[SpeedOptions.Length];
        for (int i = 0; i < SpeedOptions.Length; i++)
        {
            int steps = SpeedOptions[i].Steps;
            var button = new Button
            {
                Text = SpeedOptions[i].Label,
                ToggleMode = true,
                ButtonGroup = group,
                // No keyboard focus, or Space would also "click" the last-pressed button.
                FocusMode = Control.FocusModeEnum.None,
            };
            button.Pressed += () => WaterSpeedRequested?.Invoke(steps);
            speedRow.AddChild(button);
            _speedButtons[i] = button;
        }
        root.AddChild(speedRow);

        _label = new Label();
        // Monospace so the layer columns line up.
        _label.AddThemeFontOverride("font", new SystemFont { FontNames = new[] { "Consolas", "Courier New", "monospace" } });
        _label.AddThemeFontSizeOverride("font_size", 15);
        _label.AddThemeConstantOverride("outline_size", 5);
        _label.AddThemeColorOverride("font_outline_color", Colors.Black);
        root.AddChild(_label);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.Space: WaterSpeedRequested?.Invoke(_currentSteps == 0 ? _resumeSteps : 0); break;
            case Key.Key1: WaterSpeedRequested?.Invoke(1); break;
            case Key.Key2: WaterSpeedRequested?.Invoke(2); break;
            case Key.Key4: WaterSpeedRequested?.Invoke(4); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    public void Refresh(Simulation sim, Vector2I? hovered, int terrainChunksRebuilt, int waterChunksAnimating, int chunkTotal,
        bool strataColoring)
    {
        var terrain = sim.Terrain;
        var water = sim.Water;

        _currentSteps = sim.WaterStepsPerTick;
        if (_currentSteps > 0) _resumeSteps = _currentSteps;
        for (int i = 0; i < SpeedOptions.Length; i++)
            _speedButtons[i].SetPressedNoSignal(SpeedOptions[i].Steps == _currentSteps);

        _text.Clear();
        Line("LMB dig (hold to repeat)  RMB-drag rotate  MMB-drag/WASD pan  Wheel zoom");
        Line("Water speed: Space pause/resume, 1 / 2 / 4");
        Line($"Colour (C): {(strataColoring ? "layer at each point's depth" : "exposed layer per cell")}");
        Line($"Tick {sim.Tick}   Chunks rebuilt: terrain {terrainChunksRebuilt}/{chunkTotal} (last dig), " +
             $"water animating {waterChunksAnimating}/{chunkTotal}");
        Line($"Water on map {water.TotalMm / 1000.0,8:0.0} m³   in {water.AddedMm / 1000.0:0} m³   " +
             $"drained {water.DrainedMm / 1000.0:0} m³");

        if (hovered is { } c)
        {
            Line();
            Line($"Cell ({c.X}, {c.Y})  surface {terrain.SurfaceHeightCm(c.X, c.Y) / 100f:0.00} m  " +
                 $"exposed: {terrain.ExposedLayer(c.X, c.Y)}");
            Line($"  Water      {water.DepthMm(c.X, c.Y),5} mm");
            for (int l = 0; l < TerrainGrid.LooseLayerCount; l++)
                Line($"  {(Layer)l,-11}{terrain.ThicknessCm(c.X, c.Y, (Layer)l),5} cm");
        }

        Line();
        Line("Removed so far:");
        for (int l = 0; l < TerrainGrid.LooseLayerCount; l++)
            Line($"  {(Layer)l,-11}{terrain.RemovedCm((Layer)l) / 100f,8:0.00} m³");

        _label.Text = _text.ToString();
    }

    // Not AppendLine: on Windows that writes \r\n, and Label renders the \r as an extra blank line.
    private void Line(string text = "") => _text.Append(text).Append('\n');
}
