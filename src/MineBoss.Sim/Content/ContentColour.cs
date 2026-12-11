using System.Globalization;

namespace MineBoss.Sim;

/// <summary>An sRGB colour from content files. The sim never uses it; it is carried for the view.</summary>
public readonly record struct ContentColour(byte R, byte G, byte B)
{
    /// <summary>Parses "#RRGGBB".</summary>
    public static bool TryParse(string text, out ContentColour colour)
    {
        colour = default;
        if (text.Length != 7 || text[0] != '#')
        {
            return false;
        }

        if (!uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint rgb))
        {
            return false;
        }

        colour = new ContentColour((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return true;
    }

    public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";
}
