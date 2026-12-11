using Godot;
using MineBoss.Sim;

namespace MineBoss.Game.View;

/// <summary>Layer colours for the view, read from content (materials.json) only.</summary>
public sealed class LayerPalette
{
    private readonly Color[] _colors;

    public LayerPalette(GameContent content)
    {
        _colors = new Color[content.Layers.Count];
        Names = new string[content.Layers.Count];
        for (int i = 0; i < _colors.Length; i++)
        {
            MaterialDef material = content.Layers[i].Material;
            ContentColour c = material.Colour;
            // sRGB, as authored; the shader and vertex colours convert to linear.
            _colors[i] = new Color(c.R / 255f, c.G / 255f, c.B / 255f);
            Names[i] = material.DisplayName;
        }
    }

    public int Count => _colors.Length;

    public string[] Names { get; }

    public Color this[int layer] => _colors[layer];

    public string Hex(int layer) => _colors[layer].ToHtml(false);
}
