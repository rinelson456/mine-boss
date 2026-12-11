using System.Text.Json;
using System.Text.RegularExpressions;

namespace MineBoss.Sim;

/// <summary>
/// Loads and validates content from the data/ folder (ARC-06). Fails fast: any problem throws a
/// <see cref="ContentLoadException"/> listing every error found, and nothing partially loaded escapes.
/// Engine-free (System.Text.Json only) so tests and headless runs load exactly what the game loads.
/// </summary>
public static partial class ContentLoader
{
    public const string MaterialsFile = "materials.json";
    public const string TerrainFile = "terrain.json";
    public const string WaterFile = "water.json";

    /// <summary>Format versions this build can read, per file. Unknown versions are refused, not guessed at.</summary>
    public static readonly IReadOnlyList<int> SupportedMaterialsVersions = new[] { 1 };
    public static readonly IReadOnlyList<int> SupportedTerrainVersions = new[] { 1 };
    public static readonly IReadOnlyList<int> SupportedWaterVersions = new[] { 1 };

    public const int MinHardness = 1;
    public const int MaxHardness = 10;
    public const int MaxDensityKgPerM3 = 25_000; // denser than any natural material; catches unit mistakes

    private static readonly string[] KnownFiles = { MaterialsFile, TerrainFile, WaterFile };

    public static GameContent LoadDirectory(string directory)
    {
        if (!Directory.Exists(directory))
        {
            throw new ContentLoadException(new[] { $"Content folder not found: {directory}" });
        }

        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string path in Directory.GetFiles(directory, "*.json").OrderBy(p => p, StringComparer.Ordinal))
        {
            files.Add(Path.GetFileName(path), File.ReadAllText(path));
        }

        return Load(files);
    }

    /// <summary>Loads from file name to JSON text. Used by tests, and by LoadDirectory.</summary>
    public static GameContent Load(IReadOnlyDictionary<string, string> files)
    {
        var errors = new List<string>();
        foreach (string name in files.Keys.OrderBy(n => n, StringComparer.Ordinal))
        {
            if (!KnownFiles.Contains(name))
            {
                errors.Add($"{name}: unknown content file (expected one of: {string.Join(", ", KnownFiles)}).");
            }
        }

        MaterialsData? materials = Required(files, MaterialsFile, errors) is string materialsJson
            ? LoadMaterials(materialsJson, errors)
            : null;
        Versioned<TerrainSettings>? terrain = Required(files, TerrainFile, errors) is string terrainJson
            ? LoadTerrain(terrainJson, materials, errors)
            : null;
        Versioned<WaterSettings>? water = Required(files, WaterFile, errors) is string waterJson
            ? LoadWater(waterJson, errors)
            : null;

        if (errors.Count > 0 || materials is null || terrain is null || water is null)
        {
            throw new ContentLoadException(errors);
        }

        return new GameContent(
            new ContentVersions(materials.Version, terrain.Version, water.Version),
            materials.Materials,
            materials.Layers,
            terrain.Value,
            water.Value);
    }

    private static string? Required(IReadOnlyDictionary<string, string> files, string name, List<string> errors)
    {
        if (files.TryGetValue(name, out string? json))
        {
            return json;
        }

        errors.Add($"{name}: required file is missing.");
        return null;
    }

    private sealed record MaterialsData(
        int Version, List<MaterialDef> Materials, List<LayerDef> Layers, IReadOnlyDictionary<string, MaterialDef> ById);

    private sealed record Versioned<T>(int Version, T Value);

    private static MaterialsData? LoadMaterials(string json, List<string> errors)
    {
        const string file = MaterialsFile;
        int errorsBefore = errors.Count;

        using JsonDocument? document = Parse(file, json, errors);
        if (document is null)
        {
            return null;
        }

        JsonFields? root = JsonFields.Open(file, document.RootElement, "", errors);
        if (root is null)
        {
            return null;
        }

        int? version = ReadVersion(root, SupportedMaterialsVersions);

        var materials = new List<MaterialDef>();
        var byId = new Dictionary<string, MaterialDef>(StringComparer.Ordinal);
        // Ids of materials that were declared but failed validation. They are already reported, so
        // layers naming them must not add "unknown material" on top: one mistake, one error.
        var declaredButInvalid = new HashSet<string>(StringComparer.Ordinal);
        bool materialsReadable = false;
        if (root.RequiredArray("materials") is JsonElement materialArray)
        {
            materialsReadable = true;
            int index = 0;
            foreach (JsonElement element in materialArray.EnumerateArray())
            {
                string path = $"materials[{index++}]";
                MaterialDef? material = ReadMaterial(file, element, path, errors, out string? declaredId);
                if (material is null)
                {
                    if (declaredId is not null)
                    {
                        declaredButInvalid.Add(declaredId);
                    }

                    continue;
                }

                if (!byId.TryAdd(material.Id, material))
                {
                    errors.Add($"{file}: {path}.id: duplicate id '{material.Id}'.");
                    continue;
                }

                materials.Add(material);
            }
        }

        var layers = new List<LayerDef>();
        if (root.RequiredArray("layers") is JsonElement layerArray)
        {
            int count = layerArray.GetArrayLength();
            var used = new HashSet<string>(StringComparer.Ordinal);
            int index = 0;
            foreach (JsonElement element in layerArray.EnumerateArray())
            {
                LayerDef? layer = ReadLayer(
                    file, element, $"layers[{index}]", index == count - 1, byId, materialsReadable, declaredButInvalid, used, errors);
                if (layer is not null)
                {
                    layers.Add(layer);
                }

                index++;
            }
        }

        root.RejectUnknownFields();

        return errors.Count == errorsBefore
            ? new MaterialsData(version!.Value, materials, layers, byId)
            : null;
    }

    private static Versioned<TerrainSettings>? LoadTerrain(string json, MaterialsData? materials, List<string> errors)
    {
        const string file = TerrainFile;
        int errorsBefore = errors.Count;
        using JsonDocument? document = Parse(file, json, errors);
        JsonFields? root = document is null ? null : JsonFields.Open(file, document.RootElement, "", errors);
        if (root is null)
        {
            return null;
        }

        int? version = ReadVersion(root, SupportedTerrainVersions);

        int? width = null, depth = null, cellSize = null;
        if (root.RequiredObject("map") is JsonFields map)
        {
            width = map.RequiredInt("widthCells", 16, 1024);
            depth = map.RequiredInt("depthCells", 16, 1024);
            cellSize = map.RequiredInt("cellSizeCm", 10, 1000);
            map.RejectUnknownFields();
        }

        int? valleyHalf = null, channelHalf = null, drop = null, bedBase = null, hillBase = null, relief = null, detail = null;
        var scoured = new List<MaterialDef>();
        if (root.RequiredObject("valley") is JsonFields valley)
        {
            valleyHalf = valley.RequiredInt("valleyHalfWidthCells", 1, 512);
            channelHalf = valley.RequiredInt("channelHalfWidthCells", 0, 64);
            if (valleyHalf is int v && channelHalf is int c && c >= v)
            {
                valley.Error("channelHalfWidthCells", $"{c} must be less than valleyHalfWidthCells {v}.");
            }

            drop = valley.RequiredInt("creekDropCm", 0, 100_000);
            bedBase = valley.RequiredInt("bedBaseCm", 1, 1_000_000);
            hillBase = valley.RequiredInt("hillBaseCm", 1, 1_000_000);
            if (bedBase is int bed && hillBase is int hill && hill <= bed)
            {
                // Banks below the bed would let the creek spill out of its valley.
                valley.Error("hillBaseCm", $"{hill} must be greater than bedBaseCm {bed}.");
            }

            relief = valley.RequiredInt("hillReliefCm", 0, 100_000);
            detail = valley.RequiredInt("hillDetailCm", 0, 100_000);

            if (valley.RequiredArray("scouredInChannel", allowEmpty: true) is JsonElement list)
            {
                int index = 0;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (JsonElement item in list.EnumerateArray())
                {
                    string name = $"scouredInChannel[{index++}]";
                    if (item.ValueKind != JsonValueKind.String)
                    {
                        valley.Error(name, "must be a material id string.");
                        continue;
                    }

                    string id = item.GetString()!;
                    if (materials is null)
                    {
                        continue; // materials.json is broken and already reported
                    }

                    LayerDef? layer = materials.Layers.FirstOrDefault(l => l.Material.Id == id);
                    if (!materials.ById.ContainsKey(id))
                    {
                        valley.Error(name, $"unknown material '{id}'.");
                    }
                    else if (layer is null)
                    {
                        valley.Error(name, $"'{id}' is not in the layer stack.");
                    }
                    else if (layer.IsBottom)
                    {
                        valley.Error(name, $"'{id}' is the bottom layer; the creek can't scour through it.");
                    }
                    else if (!seen.Add(id))
                    {
                        valley.Error(name, $"'{id}' is listed more than once.");
                    }
                    else
                    {
                        scoured.Add(layer.Material);
                    }
                }
            }

            valley.RejectUnknownFields();
        }

        int? effort = null;
        if (root.RequiredObject("digging") is JsonFields digging)
        {
            effort = digging.RequiredInt("debugEffortPerTick", 1, 1_000_000);
            digging.RejectUnknownFields();
        }

        root.RejectUnknownFields();
        if (errors.Count != errorsBefore)
        {
            return null;
        }

        return new Versioned<TerrainSettings>(version!.Value, new TerrainSettings(
            width!.Value, depth!.Value, cellSize!.Value,
            valleyHalf!.Value, channelHalf!.Value, drop!.Value, bedBase!.Value, hillBase!.Value,
            relief!.Value, detail!.Value, scoured.AsReadOnly(), effort!.Value));
    }

    private static Versioned<WaterSettings>? LoadWater(string json, List<string> errors)
    {
        const string file = WaterFile;
        int errorsBefore = errors.Count;
        using JsonDocument? document = Parse(file, json, errors);
        JsonFields? root = document is null ? null : JsonFields.Open(file, document.RootElement, "", errors);
        if (root is null)
        {
            return null;
        }

        int? version = ReadVersion(root, SupportedWaterVersions);
        int? inflow = root.RequiredInt("sourceInflowMmPerStep", 0, 10_000);
        // Retention of 1000 would mean no damping at all: flow would never settle.
        int? damping = root.RequiredInt("dampingPermille", 0, 999);
        int? gain = root.RequiredInt("gainPermille", 1, 1000);
        int? warmup = root.RequiredInt("warmupSteps", 0, 100_000);
        root.RejectUnknownFields();

        return errors.Count == errorsBefore
            ? new Versioned<WaterSettings>(version!.Value, new WaterSettings(inflow!.Value, damping!.Value, gain!.Value, warmup!.Value))
            : null;
    }

    private static int? ReadVersion(JsonFields root, IReadOnlyList<int> supported)
    {
        int? version = root.RequiredInt("version");
        if (version is int v && !supported.Contains(v))
        {
            root.Error("version", $"unsupported version {v} (this build reads {string.Join(", ", supported)}).");
            return null;
        }

        return version;
    }

    private static MaterialDef? ReadMaterial(
        string file, JsonElement element, string path, List<string> errors, out string? declaredId)
    {
        declaredId = null;
        JsonFields? fields = JsonFields.Open(file, element, path, errors);
        if (fields is null)
        {
            return null;
        }

        int errorsBefore = errors.Count;
        string? id = fields.RequiredString("id");
        declaredId = id;
        if (id is not null && !IdPattern().IsMatch(id))
        {
            fields.Error("id", $"'{id}' must be lowercase letters, digits and underscores, starting with a letter.");
        }

        string? displayName = fields.RequiredString("displayName");
        if (displayName is not null && displayName.Trim().Length == 0)
        {
            fields.Error("displayName", "must not be blank.");
        }

        string? colourText = fields.RequiredString("colour");
        ContentColour colour = default;
        if (colourText is not null && !ContentColour.TryParse(colourText, out colour))
        {
            fields.Error("colour", $"'{colourText}' must be #RRGGBB.");
        }

        int? hardness = fields.RequiredInt("hardness");
        if (hardness is int h && (h < MinHardness || h > MaxHardness))
        {
            fields.Error("hardness", $"{h} must be {MinHardness}..{MaxHardness}.");
        }

        int? density = fields.RequiredInt("densityKgPerM3");
        if (density is int d && (d <= 0 || d > MaxDensityKgPerM3))
        {
            fields.Error("densityKgPerM3", $"{d} must be 1..{MaxDensityKgPerM3}.");
        }

        fields.RejectUnknownFields();
        return errors.Count == errorsBefore
            ? new MaterialDef(id!, displayName!, colour, hardness!.Value, density!.Value)
            : null;
    }

    private static LayerDef? ReadLayer(
        string file,
        JsonElement element,
        string path,
        bool isBottom,
        IReadOnlyDictionary<string, MaterialDef> materials,
        bool materialsReadable,
        HashSet<string> declaredButInvalid,
        HashSet<string> used,
        List<string> errors)
    {
        JsonFields? fields = JsonFields.Open(file, element, path, errors);
        if (fields is null)
        {
            return null;
        }

        int errorsBefore = errors.Count;
        string? materialId = fields.RequiredString("material");
        MaterialDef? material = null;
        if (materialId is not null)
        {
            if (!materials.TryGetValue(materialId, out material))
            {
                // If the material was declared but is broken, or the list is unreadable, that is
                // already reported; the layer is simply not built (material stays null).
                if (materialsReadable && !declaredButInvalid.Contains(materialId))
                {
                    fields.Error("material", $"unknown material '{materialId}'.");
                }
            }
            else if (!used.Add(materialId))
            {
                fields.Error("material", $"'{materialId}' appears in the stack more than once.");
            }
        }

        int? min = null;
        int? max = null;
        if (isBottom)
        {
            // The bottom layer (bedrock) runs down without limit, so a thickness would be meaningless.
            foreach (string name in new[] { "minThicknessCm", "maxThicknessCm" })
            {
                if (fields.Has(name))
                {
                    fields.Error(name, "the bottom layer has no thickness; remove this field.");
                }
            }
        }
        else
        {
            min = fields.RequiredInt("minThicknessCm");
            max = fields.RequiredInt("maxThicknessCm");
            if (min is <= 0)
            {
                fields.Error("minThicknessCm", $"{min} must be greater than 0.");
            }

            if (max is <= 0)
            {
                fields.Error("maxThicknessCm", $"{max} must be greater than 0.");
            }

            if (min is int lo && max is int hi && lo > hi)
            {
                fields.Error("maxThicknessCm", $"{hi} is less than minThicknessCm {lo}.");
            }
        }

        fields.RejectUnknownFields();
        return errors.Count == errorsBefore && material is not null ? new LayerDef(material, min, max) : null;
    }

    private static JsonDocument? Parse(string file, string json, List<string> errors)
    {
        try
        {
            return JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        }
        catch (JsonException ex)
        {
            long line = (ex.LineNumber ?? 0) + 1;
            long column = (ex.BytePositionInLine ?? 0) + 1;
            errors.Add($"{file}: invalid JSON at line {line}, column {column}: {ex.Message}");
            return null;
        }
    }

    [GeneratedRegex("^[a-z][a-z0-9_]*$")]
    private static partial Regex IdPattern();
}
