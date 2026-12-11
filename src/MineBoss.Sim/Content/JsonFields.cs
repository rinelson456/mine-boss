using System.Text.Json;

namespace MineBoss.Sim;

/// <summary>
/// Reads one JSON object field by field, recording problems instead of throwing, so a single load
/// reports every error at once with its exact path. Unknown fields are errors: a typo like
/// "hardnes" must not silently fall back to a default.
/// </summary>
internal sealed class JsonFields
{
    private readonly JsonElement _element;
    private readonly string _path;
    private readonly List<string> _errors;
    private readonly string _file;
    private readonly HashSet<string> _known = new(StringComparer.Ordinal);

    private JsonFields(string file, JsonElement element, string path, List<string> errors)
    {
        _file = file;
        _element = element;
        _path = path;
        _errors = errors;
    }

    /// <summary>Returns null (after recording an error) if the element isn't an object.</summary>
    public static JsonFields? Open(string file, JsonElement element, string path, List<string> errors)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            errors.Add($"{file}: {Describe(path)}: must be an object.");
            return null;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!seen.Add(property.Name))
            {
                errors.Add($"{file}: {Join(path, property.Name)}: field appears more than once.");
            }
        }

        return new JsonFields(file, element, path, errors);
    }

    public string FieldPath(string name) => Join(_path, name);

    public void Error(string name, string message) => _errors.Add($"{_file}: {Join(_path, name)}: {message}");

    public bool Has(string name)
    {
        _known.Add(name);
        return _element.TryGetProperty(name, out _);
    }

    public string? RequiredString(string name)
    {
        if (!TryGetRequired(name, out JsonElement value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            Error(name, "must be a string.");
            return null;
        }

        return value.GetString();
    }

    public int? RequiredInt(string name) => TryGetRequired(name, out JsonElement value) ? ReadInt(name, value) : null;

    public int? OptionalInt(string name)
    {
        _known.Add(name);
        return _element.TryGetProperty(name, out JsonElement value) ? ReadInt(name, value) : null;
    }

    public JsonElement? RequiredArray(string name, bool allowEmpty = false)
    {
        if (!TryGetRequired(name, out JsonElement value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            Error(name, "must be an array.");
            return null;
        }

        if (!allowEmpty && value.GetArrayLength() == 0)
        {
            Error(name, "must not be empty.");
            return null;
        }

        return value;
    }

    /// <summary>A nested object, opened for reading. Null (after recording an error) if missing or not an object.</summary>
    public JsonFields? RequiredObject(string name)
    {
        return TryGetRequired(name, out JsonElement value)
            ? Open(_file, value, FieldPath(name), _errors)
            : null;
    }

    /// <summary>A required whole number that must lie in [min, max].</summary>
    public int? RequiredInt(string name, int min, int max)
    {
        int? value = RequiredInt(name);
        if (value is int v && (v < min || v > max))
        {
            Error(name, $"{v} must be {min}..{max}.");
            return null;
        }

        return value;
    }

    /// <summary>Call after reading every field: reports any field the reader didn't ask for.</summary>
    public void RejectUnknownFields()
    {
        foreach (JsonProperty property in _element.EnumerateObject())
        {
            if (!_known.Contains(property.Name))
            {
                Error(property.Name, "unknown field.");
            }
        }
    }

    public static string Join(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

    private static string Describe(string path) => path.Length == 0 ? "(top level)" : path;

    private bool TryGetRequired(string name, out JsonElement value)
    {
        _known.Add(name);
        if (_element.TryGetProperty(name, out value) && value.ValueKind != JsonValueKind.Null)
        {
            return true;
        }

        Error(name, "missing required field.");
        return false;
    }

    private int? ReadInt(string name, JsonElement value)
    {
        // TryGetInt32 rejects fractions (1.5, 1.0) and out-of-range numbers: sim values are integers.
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out int result))
        {
            Error(name, "must be a whole number.");
            return null;
        }

        return result;
    }
}
