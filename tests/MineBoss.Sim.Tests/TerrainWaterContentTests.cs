using System.Text.Json.Nodes;
using MineBoss.Sim;
using MineBoss.Sim.Tests.TestWorld;

namespace MineBoss.Sim.Tests;

/// <summary>Loading and validation of terrain.json and water.json.</summary>
public class TerrainWaterContentTests
{
    [Fact]
    public void RealTerrainAndWaterLoad()
    {
        GameContent content = TestContent.Real;
        TerrainSettings t = content.Terrain;
        Assert.Equal((128, 128, 100), (t.WidthCells, t.DepthCells, t.CellSizeCm));
        Assert.Equal((22, 2), (t.ValleyHalfWidthCells, t.ChannelHalfWidthCells));
        Assert.Equal(new[] { "topsoil", "overburden" }, t.ScouredInChannel.Select(m => m.Id));
        Assert.Same(content.Material("topsoil"), t.ScouredInChannel[0]);
        Assert.Equal(400, t.DebugDigEffortPerTick);

        Assert.Equal(new WaterSettings(10, 900, 250, 800), content.Water);
    }

    // ---- terrain.json ----

    [Theory]
    [InlineData("map")]
    [InlineData("valley")]
    [InlineData("digging")]
    public void MissingTerrainSection(string section) =>
        AssertTerrainError(r => r.Remove(section), $"terrain.json: {section}: missing required field.");

    [Fact]
    public void SectionMustBeAnObject() =>
        AssertTerrainError(r => r["map"] = 128, "terrain.json: map: must be an object.");

    [Theory]
    [InlineData("widthCells", 15, "15 must be 16..1024.")]
    [InlineData("depthCells", 2000, "2000 must be 16..1024.")]
    [InlineData("cellSizeCm", 0, "0 must be 10..1000.")]
    public void MapValuesOutOfRange(string field, int value, string message) =>
        AssertTerrainError(r => r["map"]![field] = value, $"terrain.json: map.{field}: {message}");

    [Fact]
    public void MissingNestedField() =>
        AssertTerrainError(r => r["map"]!.AsObject().Remove("cellSizeCm"), "terrain.json: map.cellSizeCm: missing required field.");

    [Fact]
    public void UnknownNestedField() =>
        AssertTerrainError(r => r["valley"]!["creekDrop"] = 300, "terrain.json: valley.creekDrop: unknown field.");

    [Fact]
    public void UnknownTerrainTopLevelField() =>
        AssertTerrainError(r => r["seed"] = 5, "terrain.json: seed: unknown field.");

    [Fact]
    public void ChannelMustBeNarrowerThanValley() =>
        AssertTerrainError(r => r["valley"]!["channelHalfWidthCells"] = 22, "terrain.json: valley.channelHalfWidthCells: 22 must be less than valleyHalfWidthCells 22.");

    [Fact]
    public void HillsMustBeAboveTheBed() =>
        AssertTerrainError(r => r["valley"]!["hillBaseCm"] = 1000, "terrain.json: valley.hillBaseCm: 1000 must be greater than bedBaseCm 1000.");

    [Fact]
    public void NegativeCreekDrop() =>
        AssertTerrainError(r => r["valley"]!["creekDropCm"] = -1, "terrain.json: valley.creekDropCm: -1 must be 0..100000.");

    [Fact]
    public void ScouredLayerMustBeKnown() =>
        AssertTerrainError(r => r["valley"]!["scouredInChannel"]![1] = "clay", "terrain.json: valley.scouredInChannel[1]: unknown material 'clay'.");

    [Fact]
    public void BottomLayerCannotBeScoured() =>
        AssertTerrainError(r => r["valley"]!["scouredInChannel"]!.AsArray().Add("bedrock"), "terrain.json: valley.scouredInChannel[2]: 'bedrock' is the bottom layer; the creek can't scour through it.");

    [Fact]
    public void ScouredLayerListedTwice() =>
        AssertTerrainError(r => r["valley"]!["scouredInChannel"]![1] = "topsoil", "terrain.json: valley.scouredInChannel[1]: 'topsoil' is listed more than once.");

    [Fact]
    public void ScouredEntryMustBeAString() =>
        AssertTerrainError(r => r["valley"]!["scouredInChannel"]![0] = 3, "terrain.json: valley.scouredInChannel[0]: must be a material id string.");

    [Fact]
    public void ScouredMaterialMustBeInTheLayerStack()
    {
        // Add a material that exists but isn't in the stack.
        Dictionary<string, string> files = TestContent.MaterialsWith(r => r["materials"]!.AsArray().Add(new JsonObject
        {
            ["id"] = "clay", ["displayName"] = "Clay", ["colour"] = "#AA7755", ["hardness"] = 3, ["densityKgPerM3"] = 1700,
        }));
        JsonObject terrain = JsonNode.Parse(files[ContentLoader.TerrainFile])!.AsObject();
        terrain["valley"]!["scouredInChannel"]!.AsArray().Add("clay");
        files[ContentLoader.TerrainFile] = terrain.ToJsonString();

        ContentLoadException ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));
        Assert.Equal(new[] { "terrain.json: valley.scouredInChannel[2]: 'clay' is not in the layer stack." }, ex.Errors);
    }

    [Fact]
    public void NoScouringIsAllowed()
    {
        GameContent content = ContentLoader.Load(TestContent.TerrainWith(r => r["valley"]!["scouredInChannel"] = new JsonArray()));
        Assert.Empty(content.Terrain.ScouredInChannel);
    }

    [Fact]
    public void BrokenMaterialsDoNotCascadeIntoTerrainErrors()
    {
        // materials.json is unreadable, so terrain.json's references can't be checked: one error, not three.
        ContentLoadException ex = Assert.Throws<ContentLoadException>(() =>
            ContentLoader.Load(TestContent.FilesWithText(ContentLoader.MaterialsFile, "[]")));
        Assert.Equal(new[] { "materials.json: (top level): must be an object." }, ex.Errors);
    }

    [Fact]
    public void DebugEffortMustBePositive() =>
        AssertTerrainError(r => r["digging"]!["debugEffortPerTick"] = 0, "terrain.json: digging.debugEffortPerTick: 0 must be 1..1000000.");

    [Fact]
    public void UnsupportedTerrainVersion() =>
        AssertTerrainError(r => r["version"] = 2, "terrain.json: version: unsupported version 2");

    // ---- water.json ----

    [Theory]
    [InlineData("sourceInflowMmPerStep")]
    [InlineData("dampingPermille")]
    [InlineData("gainPermille")]
    [InlineData("warmupSteps")]
    public void MissingWaterField(string field) =>
        AssertWaterError(r => r.Remove(field), $"water.json: {field}: missing required field.");

    [Theory]
    [InlineData("sourceInflowMmPerStep", -1, "-1 must be 0..10000.")]
    [InlineData("dampingPermille", 1000, "1000 must be 0..999.")]
    [InlineData("gainPermille", 0, "0 must be 1..1000.")]
    [InlineData("warmupSteps", -5, "-5 must be 0..100000.")]
    public void WaterValuesOutOfRange(string field, int value, string message) =>
        AssertWaterError(r => r[field] = value, $"water.json: {field}: {message}");

    [Fact]
    public void FractionalWaterValue() =>
        AssertWaterError(r => r["gainPermille"] = 250.5, "water.json: gainPermille: must be a whole number.");

    [Fact]
    public void UnknownWaterField() =>
        AssertWaterError(r => r["damping"] = 900, "water.json: damping: unknown field.");

    [Fact]
    public void UnsupportedWaterVersion() =>
        AssertWaterError(r => r["version"] = 0, "water.json: version: unsupported version 0");

    // ---- fingerprint ----

    [Theory]
    [InlineData("terrain.json")]
    [InlineData("water.json")]
    public void FingerprintCoversTerrainAndWater(string file)
    {
        Dictionary<string, string> files = file == ContentLoader.TerrainFile
            ? TestContent.TerrainWith(r => r["valley"]!["creekDropCm"] = 301)
            : TestContent.WaterWith(r => r["dampingPermille"] = 899);
        Assert.NotEqual(TestContent.Real.Fingerprint, ContentLoader.Load(files).Fingerprint);
    }

    private static void AssertTerrainError(Action<JsonObject> edit, string expectedStart) =>
        AssertOneError(TestContent.TerrainWith(edit), expectedStart);

    private static void AssertWaterError(Action<JsonObject> edit, string expectedStart) =>
        AssertOneError(TestContent.WaterWith(edit), expectedStart);

    private static void AssertOneError(Dictionary<string, string> files, string expectedStart)
    {
        ContentLoadException ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));
        string error = Assert.Single(ex.Errors);
        Assert.StartsWith(expectedStart, error, StringComparison.Ordinal);
    }
}
