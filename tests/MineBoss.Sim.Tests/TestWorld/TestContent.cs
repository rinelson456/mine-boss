using System.Text.Json.Nodes;
using MineBoss.Sim;

namespace MineBoss.Sim.Tests.TestWorld;

/// <summary>The repo's real data/ folder (copied next to the test assembly), plus helpers for edited copies.</summary>
public static class TestContent
{
    public static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "data");

    private static readonly Lazy<GameContent> LazyReal = new(() => ContentLoader.LoadDirectory(DataDirectory));

    public static GameContent Real => LazyReal.Value;

    public static string RealMaterialsJson => File.ReadAllText(Path.Combine(DataDirectory, ContentLoader.MaterialsFile));

    /// <summary>The real materials.json with an edit applied, as a file map ready for ContentLoader.Load.</summary>
    public static Dictionary<string, string> MaterialsWith(Action<JsonObject> edit)
    {
        JsonObject root = JsonNode.Parse(RealMaterialsJson)!.AsObject();
        edit(root);
        return new Dictionary<string, string> { [ContentLoader.MaterialsFile] = root.ToJsonString() };
    }

    public static JsonObject Material(JsonObject root, int index) => root["materials"]![index]!.AsObject();

    public static JsonObject Layer(JsonObject root, int index) => root["layers"]![index]!.AsObject();
}
