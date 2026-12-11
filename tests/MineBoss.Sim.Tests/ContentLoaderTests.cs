using System.Text.Json.Nodes;
using MineBoss.Sim;
using MineBoss.Sim.Tests.TestWorld;

namespace MineBoss.Sim.Tests;

public class ContentLoaderTests
{
    // ---- Valid content ----

    [Fact]
    public void RealDataLoads()
    {
        GameContent content = ContentLoader.LoadDirectory(TestContent.DataDirectory);

        Assert.Equal(new ContentVersions(1, 1, 1), content.Versions);
        Assert.Equal(
            new[] { "topsoil", "overburden", "gravel", "pay_streak", "bedrock" },
            content.Materials.Select(m => m.Id));
        Assert.Equal(
            new[] { "Topsoil", "Overburden", "Gravel", "Pay streak", "Bedrock" },
            content.Materials.Select(m => m.DisplayName));

        MaterialDef pay = content.Material("pay_streak");
        Assert.Equal(new ContentColour(0xD9, 0x9E, 0x26), pay.Colour);
        Assert.Equal(5, pay.Hardness);
        Assert.Equal(2000, pay.DensityKgPerM3);
    }

    [Fact]
    public void RealLayersRunTopToBottomWithBedrockLast()
    {
        GameContent content = TestContent.Real;
        Assert.Equal(content.Materials.Select(m => m.Id), content.Layers.Select(l => l.Material.Id));

        LayerDef topsoil = content.Layers[0];
        Assert.Same(content.Material("topsoil"), topsoil.Material);
        Assert.Equal((20, 50), (topsoil.MinThicknessCm, topsoil.MaxThicknessCm));
        Assert.All(content.Layers.Take(4), l => Assert.False(l.IsBottom));

        LayerDef bottom = content.Layers[^1];
        Assert.True(bottom.IsBottom);
        Assert.Null(bottom.MinThicknessCm);
        Assert.Null(bottom.MaxThicknessCm);
    }

    [Fact]
    public void ContentIsReadOnly()
    {
        GameContent content = TestContent.Real;
        Assert.Throws<NotSupportedException>(() => ((IList<MaterialDef>)content.Materials)[0] = content.Materials[1]);
        Assert.Throws<NotSupportedException>(() => ((IList<LayerDef>)content.Layers).RemoveAt(0));
    }

    [Fact]
    public void UnknownMaterialLookupThrows()
    {
        Assert.Throws<KeyNotFoundException>(() => TestContent.Real.Material("quartz"));
        Assert.False(TestContent.Real.TryGetMaterial("quartz", out _));
    }

    [Fact]
    public void CommentsAreAllowed()
    {
        string json = "// materials\n" + TestContent.RealMaterialsJson;
        GameContent content = ContentLoader.Load(TestContent.FilesWithText(ContentLoader.MaterialsFile, json));
        Assert.Equal(5, content.Materials.Count);
    }

    // ---- Files and syntax ----

    [Fact]
    public void MissingFolderIsAnError()
    {
        AssertSingleError(() => ContentLoader.LoadDirectory(Path.Combine(TestContent.DataDirectory, "nope")), "Content folder not found");
    }

    [Fact]
    public void MissingFilesAreErrors()
    {
        ContentLoadException ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(new Dictionary<string, string>()));
        Assert.Equal(
            new[] { "materials.json: required file is missing.", "terrain.json: required file is missing.", "water.json: required file is missing." },
            ex.Errors);
    }

    [Theory]
    [InlineData("materials.json")]
    [InlineData("terrain.json")]
    [InlineData("water.json")]
    public void EachFileIsRequired(string file)
    {
        Dictionary<string, string> files = TestContent.RealFiles();
        files.Remove(file);
        AssertSingleError(() => ContentLoader.Load(files), $"{file}: required file is missing.");
    }

    [Fact]
    public void UnknownFileIsAnError()
    {
        Dictionary<string, string> files = TestContent.MaterialsWith(_ => { });
        files["tools.json"] = "{}";
        AssertSingleError(() => ContentLoader.Load(files), "tools.json: unknown content file");
    }

    [Fact]
    public void InvalidJsonReportsLine()
    {
        var files = TestContent.FilesWithText(ContentLoader.MaterialsFile, "{\n  \"version\": 1,\n  oops\n}");
        AssertSingleError(() => ContentLoader.Load(files), "materials.json: invalid JSON at line 3");
    }

    [Fact]
    public void RootMustBeAnObject()
    {
        var files = TestContent.FilesWithText(ContentLoader.MaterialsFile, "[]");
        AssertSingleError(() => ContentLoader.Load(files), "materials.json: (top level): must be an object.");
    }

    // ---- Versions ----

    [Fact]
    public void MissingVersion() =>
        AssertSingleError(r => r.Remove("version"), "materials.json: version: missing required field.");

    [Fact]
    public void UnsupportedVersion() =>
        AssertSingleError(r => r["version"] = 2, "materials.json: version: unsupported version 2");

    [Fact]
    public void FractionalVersion() =>
        AssertSingleError(r => r["version"] = 1.5, "materials.json: version: must be a whole number.");

    // ---- Structure ----

    [Fact]
    public void MissingMaterials() =>
        AssertSingleError(r => r.Remove("materials"), "materials.json: materials: missing required field.");

    [Fact]
    public void EmptyMaterials() =>
        AssertSingleError(r =>
        {
            r["materials"] = new JsonArray();
            r["layers"] = new JsonArray(new JsonObject { ["material"] = "bedrock" });
        }, "materials.json: materials: must not be empty.");

    [Fact]
    public void MaterialsMustBeAnArray() =>
        AssertSingleError(r => r["materials"] = "lots", "materials.json: materials: must be an array.", allowMore: true);

    [Fact]
    public void MaterialEntryMustBeAnObject() =>
        AssertSingleError(r => r["materials"]!.AsArray()[0] = 7, "materials.json: materials[0]: must be an object.", allowMore: true);

    [Fact]
    public void UnknownTopLevelField() =>
        AssertSingleError(r => r["materilas"] = new JsonArray(), "materials.json: materilas: unknown field.");

    [Fact]
    public void DuplicateJsonKey()
    {
        string json = TestContent.RealMaterialsJson.Replace("\"version\": 1,", "\"version\": 1, \"version\": 1,");
        var files = TestContent.FilesWithText(ContentLoader.MaterialsFile, json);
        AssertSingleError(() => ContentLoader.Load(files), "materials.json: version: field appears more than once.");
    }

    // ---- Material fields ----

    [Theory]
    [InlineData("id")]
    [InlineData("displayName")]
    [InlineData("colour")]
    [InlineData("hardness")]
    [InlineData("densityKgPerM3")]
    public void MissingMaterialField(string field) =>
        AssertSingleError(r => TestContent.Material(r, 1).Remove(field), $"materials.json: materials[1].{field}: missing required field.", allowMore: field == "id");

    [Fact]
    public void NullCountsAsMissing() =>
        AssertSingleError(r => TestContent.Material(r, 1)["hardness"] = null, "materials.json: materials[1].hardness: missing required field.");

    [Fact]
    public void WrongTypeForInteger() =>
        AssertSingleError(r => TestContent.Material(r, 2)["hardness"] = "4", "materials.json: materials[2].hardness: must be a whole number.");

    [Fact]
    public void FractionForInteger() =>
        AssertSingleError(r => TestContent.Material(r, 2)["densityKgPerM3"] = 1900.5, "materials.json: materials[2].densityKgPerM3: must be a whole number.");

    [Fact]
    public void WrongTypeForString() =>
        AssertSingleError(r => TestContent.Material(r, 2)["displayName"] = 5, "materials.json: materials[2].displayName: must be a string.");

    [Fact]
    public void UnknownMaterialField() =>
        AssertSingleError(r => TestContent.Material(r, 0)["hardnes"] = 2, "materials.json: materials[0].hardnes: unknown field.");

    [Theory]
    [InlineData("Topsoil")]
    [InlineData("pay-streak")]
    [InlineData("2nd_gravel")]
    [InlineData("")]
    public void BadIdFormat(string id) =>
        AssertSingleError(r => TestContent.Material(r, 0)["id"] = id, "materials.json: materials[0].id: ", allowMore: true);

    [Fact]
    public void BlankDisplayName() =>
        AssertSingleError(r => TestContent.Material(r, 0)["displayName"] = "  ", "materials.json: materials[0].displayName: must not be blank.");

    [Theory]
    [InlineData("576633")]
    [InlineData("#5766")]
    [InlineData("#57663G")]
    [InlineData("green")]
    public void BadColour(string colour) =>
        AssertSingleError(r => TestContent.Material(r, 0)["colour"] = colour, "materials.json: materials[0].colour: ");

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(-3)]
    public void HardnessOutOfRange(int hardness) =>
        AssertSingleError(r => TestContent.Material(r, 0)["hardness"] = hardness, $"materials.json: materials[0].hardness: {hardness} must be 1..10.");

    [Theory]
    [InlineData(0)]
    [InlineData(-1300)]
    [InlineData(26_000)]
    public void DensityOutOfRange(int density) =>
        AssertSingleError(r => TestContent.Material(r, 0)["densityKgPerM3"] = density, $"materials.json: materials[0].densityKgPerM3: {density} must be 1..25000.");

    [Fact]
    public void DuplicateMaterialId() =>
        AssertSingleError(r => TestContent.Material(r, 2)["id"] = "overburden", "materials.json: materials[2].id: duplicate id 'overburden'.", allowMore: true);

    [Fact]
    public void BrokenMaterialDoesNotCascadeIntoLayerErrors() =>
        AssertSingleError(r => TestContent.Material(r, 3)["hardness"] = 99, "materials.json: materials[3].hardness: 99 must be 1..10.");

    // ---- Layers ----

    [Fact]
    public void MissingLayers() =>
        AssertSingleError(r => r.Remove("layers"), "materials.json: layers: missing required field.");

    [Fact]
    public void UnknownLayerMaterial() =>
        AssertSingleError(r => TestContent.Layer(r, 2)["material"] = "quartz", "materials.json: layers[2].material: unknown material 'quartz'.");

    [Fact]
    public void MaterialAppearsTwiceInStack() =>
        AssertSingleError(r => TestContent.Layer(r, 2)["material"] = "topsoil", "materials.json: layers[2].material: 'topsoil' appears in the stack more than once.");

    [Theory]
    [InlineData("minThicknessCm")]
    [InlineData("maxThicknessCm")]
    public void MissingThickness(string field) =>
        AssertSingleError(r => TestContent.Layer(r, 1).Remove(field), $"materials.json: layers[1].{field}: missing required field.");

    [Theory]
    [InlineData("minThicknessCm", 0)]
    [InlineData("maxThicknessCm", -10)]
    public void ThicknessMustBePositive(string field, int value) =>
        AssertSingleError(r => TestContent.Layer(r, 0)[field] = value, $"materials.json: layers[0].{field}: {value} must be greater than 0.", allowMore: true);

    [Fact]
    public void MinGreaterThanMax() =>
        AssertSingleError(r => TestContent.Layer(r, 3)["minThicknessCm"] = 150, "materials.json: layers[3].maxThicknessCm: 100 is less than minThicknessCm 150.");

    [Fact]
    public void MinEqualToMaxIsAllowed()
    {
        GameContent content = ContentLoader.Load(TestContent.MaterialsWith(r => TestContent.Layer(r, 3)["minThicknessCm"] = 100));
        Assert.Equal((100, 100), (content.Layers[3].MinThicknessCm, content.Layers[3].MaxThicknessCm));
    }

    [Theory]
    [InlineData("minThicknessCm")]
    [InlineData("maxThicknessCm")]
    public void BottomLayerHasNoThickness(string field) =>
        AssertSingleError(r => TestContent.Layer(r, 4)[field] = 100, $"materials.json: layers[4].{field}: the bottom layer has no thickness; remove this field.");

    [Fact]
    public void UnknownLayerField() =>
        AssertSingleError(r => TestContent.Layer(r, 0)["thicknessCm"] = 30, "materials.json: layers[0].thicknessCm: unknown field.");

    // ---- Reporting ----

    [Fact]
    public void EveryErrorIsReportedAtOnce()
    {
        ContentLoadException ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(TestContent.MaterialsWith(r =>
        {
            r["version"] = 9;
            TestContent.Material(r, 0)["hardness"] = 0;
            TestContent.Material(r, 3)["colour"] = "gold";
            TestContent.Layer(r, 1)["material"] = "clay";
        })));

        Assert.Equal(4, ex.Errors.Count);
        Assert.StartsWith("Content failed to load (4 errors):", ex.Message);
        Assert.All(ex.Errors, e => Assert.Contains(e, ex.Message));
    }

    // ---- Fingerprint ----

    [Fact]
    public void FingerprintIgnoresViewOnlyFields()
    {
        GameContent edited = ContentLoader.Load(TestContent.MaterialsWith(r =>
        {
            TestContent.Material(r, 2)["colour"] = "#000000";
            TestContent.Material(r, 2)["displayName"] = "River gravel";
        }));
        Assert.Equal(TestContent.Real.Fingerprint, edited.Fingerprint);
    }

    [Fact]
    public void FingerprintIgnoresFormatting()
    {
        string compact = JsonNode.Parse(TestContent.RealMaterialsJson)!.ToJsonString();
        GameContent content = ContentLoader.Load(TestContent.FilesWithText(ContentLoader.MaterialsFile, compact));
        Assert.Equal(TestContent.Real.Fingerprint, content.Fingerprint);
    }

    [Theory]
    [InlineData("hardness")]
    [InlineData("density")]
    [InlineData("thickness")]
    [InlineData("layer order")]
    public void FingerprintCoversSimFields(string change)
    {
        GameContent edited = ContentLoader.Load(TestContent.MaterialsWith(r =>
        {
            switch (change)
            {
                case "hardness":
                    TestContent.Material(r, 2)["hardness"] = 5;
                    break;
                case "density":
                    TestContent.Material(r, 2)["densityKgPerM3"] = 1901;
                    break;
                case "thickness":
                    TestContent.Layer(r, 2)["maxThicknessCm"] = 161;
                    break;
                case "layer order":
                    TestContent.Layer(r, 1)["material"] = "gravel";
                    TestContent.Layer(r, 2)["material"] = "overburden";
                    break;
            }
        }));
        Assert.NotEqual(TestContent.Real.Fingerprint, edited.Fingerprint);
    }

    // ---- Helpers ----

    private static void AssertSingleError(Action<JsonObject> edit, string expectedStart, bool allowMore = false) =>
        AssertSingleError(() => ContentLoader.Load(TestContent.MaterialsWith(edit)), expectedStart, allowMore);

    private static void AssertSingleError(Action<JsonObject> edit, params string[] expectedStarts)
    {
        ContentLoadException ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(TestContent.MaterialsWith(edit)));
        Assert.Equal(expectedStarts, ex.Errors);
    }

    /// <summary>
    /// Asserts loading fails and an error starts with the expected text. Unless allowMore, it must be
    /// the only error, which proves one mistake doesn't cascade into noise.
    /// </summary>
    private static void AssertSingleError(Func<object> load, string expectedStart, bool allowMore = false)
    {
        ContentLoadException ex = Assert.Throws<ContentLoadException>(() => load());
        if (allowMore)
        {
            Assert.Contains(ex.Errors, e => e.StartsWith(expectedStart, StringComparison.Ordinal));
        }
        else
        {
            string error = Assert.Single(ex.Errors);
            Assert.StartsWith(expectedStart, error, StringComparison.Ordinal);
        }
    }
}
