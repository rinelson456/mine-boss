using Godot;
using GodotTerrain.Sim;

namespace GodotTerrain.View;

public static class LayerColors
{
    // Picked for contrast with each neighbour in the column, so a fresh cut reads at a glance.
    private static readonly Color[] Colors =
    {
        new(0.34f, 0.40f, 0.20f), // Topsoil: grassed
        new(0.62f, 0.48f, 0.32f), // Overburden: tan clay
        new(0.50f, 0.49f, 0.45f), // Gravel: warm grey
        new(0.85f, 0.62f, 0.15f), // Pay streak: ochre
        new(0.24f, 0.26f, 0.30f), // Bedrock: slate
    };

    public static Color For(Layer layer) => Colors[(int)layer];

    /// Shader uniform form, in Layer order (topsoil ... bedrock).
    public static Vector4[] AllAsVectors()
    {
        var result = new Vector4[Colors.Length];
        for (int i = 0; i < Colors.Length; i++)
            result[i] = new Vector4(Colors[i].R, Colors[i].G, Colors[i].B, 1f);
        return result;
    }
}
