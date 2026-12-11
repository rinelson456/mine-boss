using System.Text.Json.Nodes;
using MineBoss.Sim;

namespace MineBoss.Sim.Tests.TestWorld;

/// <summary>The repo's real data/ folder (copied next to the test assembly), plus helpers for edited copies.</summary>
public static class TestContent
{
    public static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "data");

    private static readonly Lazy<GameContent> LazyReal = new(() => ContentLoader.LoadDirectory(DataDirectory));

    public static GameContent Real => LazyReal.Value;

    public static string RealJson(string file) => File.ReadAllText(Path.Combine(DataDirectory, file));

    public static string RealMaterialsJson => RealJson(ContentLoader.MaterialsFile);

    /// <summary>Every real content file, as a file map ready for ContentLoader.Load.</summary>
    public static Dictionary<string, string> RealFiles() => new()
    {
        [ContentLoader.MaterialsFile] = RealJson(ContentLoader.MaterialsFile),
        [ContentLoader.TerrainFile] = RealJson(ContentLoader.TerrainFile),
        [ContentLoader.WaterFile] = RealJson(ContentLoader.WaterFile),
    };

    /// <summary>All real files, with one of them edited.</summary>
    public static Dictionary<string, string> FilesWith(string file, Action<JsonObject> edit)
    {
        Dictionary<string, string> files = RealFiles();
        JsonObject root = JsonNode.Parse(files[file])!.AsObject();
        edit(root);
        files[file] = root.ToJsonString();
        return files;
    }

    public static Dictionary<string, string> MaterialsWith(Action<JsonObject> edit) => FilesWith(ContentLoader.MaterialsFile, edit);

    public static Dictionary<string, string> TerrainWith(Action<JsonObject> edit) => FilesWith(ContentLoader.TerrainFile, edit);

    public static Dictionary<string, string> WaterWith(Action<JsonObject> edit) => FilesWith(ContentLoader.WaterFile, edit);

    /// <summary>All real files with one replaced by raw text (for syntax and structure errors).</summary>
    public static Dictionary<string, string> FilesWithText(string file, string json)
    {
        Dictionary<string, string> files = RealFiles();
        files[file] = json;
        return files;
    }

    public static JsonObject Material(JsonObject root, int index) => root["materials"]![index]!.AsObject();

    public static JsonObject Layer(JsonObject root, int index) => root["layers"]![index]!.AsObject();
}
