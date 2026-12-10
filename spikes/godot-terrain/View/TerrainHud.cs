using System.Text;
using Godot;
using GodotTerrain.Sim;

namespace GodotTerrain.View;

public partial class TerrainHud : CanvasLayer
{
    private Label _label = null!;
    private readonly StringBuilder _text = new();

    public void Setup()
    {
        _label = new Label { Position = new Vector2(12, 10) };
        // Monospace so the layer columns line up.
        _label.AddThemeFontOverride("font", new SystemFont { FontNames = new[] { "Consolas", "Courier New", "monospace" } });
        _label.AddThemeFontSizeOverride("font_size", 15);
        _label.AddThemeConstantOverride("outline_size", 5);
        _label.AddThemeColorOverride("font_outline_color", Colors.Black);
        AddChild(_label);
    }

    public void Refresh(IReadOnlyTerrain terrain, Vector2I? hovered, int chunksRebuilt, int chunkCount, long tick)
    {
        _text.Clear();
        Line("LMB dig (hold to repeat)  RMB-drag rotate  MMB-drag/WASD pan  Wheel zoom");
        Line($"Tick {tick}   Chunks rebuilt by last dig: {chunksRebuilt} of {chunkCount}");

        if (hovered is { } c)
        {
            Line();
            Line($"Cell ({c.X}, {c.Y})  surface {terrain.SurfaceHeightCm(c.X, c.Y) / 100f:0.00} m  " +
                 $"exposed: {terrain.ExposedLayer(c.X, c.Y)}");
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
