using TKingEngine.API.Resources;
using System.Text.Json;

namespace CyA.Source.Module.Atlas;

/// <summary>Game-owned atlas definition. Atlas kinds remain game content, not engine concepts.</summary>
internal sealed record AtlasDefinition
{
    public AtlasDefinition(ResourceId id, string type, string source, int padding, int maxWidth, int maxHeight, int maxMipLevel, string? output = null)
    {
        if (!id.IsValid) throw new ArgumentException("Atlas ID must be a valid namespaced resource ID.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        if (padding < 1) throw new ArgumentOutOfRangeException(nameof(padding));
        if (maxWidth < 16 || maxHeight < 16) throw new ArgumentOutOfRangeException(nameof(maxWidth));
        if (maxMipLevel is < 0 or > 4) throw new ArgumentOutOfRangeException(nameof(maxMipLevel));

        Id = id;
        Type = type;
        Source = source;
        Output = output;
        Padding = padding;
        MaxWidth = maxWidth;
        MaxHeight = maxHeight;
        MaxMipLevel = maxMipLevel;
    }

    public ResourceId Id { get; }
    public string Type { get; }
    public string Source { get; }
    public string? Output { get; }
    public int Padding { get; }
    public int MaxWidth { get; }
    public int MaxHeight { get; }
    public int MaxMipLevel { get; }

    public static AtlasDefinition ParseJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (root.GetProperty("schemaVersion").GetInt32() != 1)
            throw new FormatException("Unsupported atlas schema version.");
        JsonElement atlas = root.GetProperty("atlas");
        ResourceId id = ResourceId.Parse(RequiredString(atlas, "id"));
        string type = RequiredString(atlas, "type");
        string source = RequiredString(atlas, "source");
        ValidateMountedDirectory(source);
        string? output = atlas.TryGetProperty("output", out JsonElement outputValue) ? outputValue.GetString() : null;
        JsonElement settings = atlas.TryGetProperty("settings", out JsonElement configured) ? configured : default;
        if (settings.ValueKind is not (JsonValueKind.Object or JsonValueKind.Undefined))
            throw new FormatException("Atlas 'settings' must be a JSON object.");
        int padding = OptionalInt(settings, "padding", 4);
        int maxWidth = OptionalInt(settings, "max_width", 2048);
        int maxHeight = OptionalInt(settings, "max_height", 2048);
        int maxMip = OptionalInt(settings, "max_mip_level", 4);
        return new AtlasDefinition(id, type, source, padding, maxWidth, maxHeight, maxMip, output);
    }

    public static TKingEngine.API.Resources.RegistrationResult RegisterJson(
        TKingEngine.API.Resources.IContentRegistry registry,
        string json,
        TKingEngine.API.Resources.ResourceProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(provenance);
        try
        {
            AtlasDefinition definition = ParseJson(json);
            return registry.RegisterCustom(definition.Id, definition, provenance);
        }
        catch (Exception exception) when (exception is JsonException or FormatException or ArgumentException or InvalidOperationException or KeyNotFoundException)
        {
            return TKingEngine.API.Resources.RegistrationResult.Failure(
                "atlas.invalid", $"'{provenance.Source}': {exception.Message}");
        }
    }

    public static TKingEngine.API.Resources.RegistrationResult RegisterMountedJson(
        TKingEngine.API.Resources.IContentRegistry registry,
        string json,
        string source)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        try
        {
            AtlasDefinition definition = ParseJson(json);
            return registry.RegisterCustom(
                definition.Id,
                definition,
                new TKingEngine.API.Resources.ResourceProvenance(definition.Id.Namespace, source));
        }
        catch (Exception exception) when (exception is JsonException or FormatException or ArgumentException or InvalidOperationException or KeyNotFoundException)
        {
            return TKingEngine.API.Resources.RegistrationResult.Failure("atlas.invalid", $"'{source}': {exception.Message}");
        }
    }

    private static string RequiredString(JsonElement element, string property)
    {
        string? value = element.GetProperty(property).GetString();
        return string.IsNullOrWhiteSpace(value)
            ? throw new FormatException($"'{property}' must be a non-empty string.")
            : value;
    }

    private static int OptionalInt(JsonElement settings, string property, int defaultValue)
        => settings.ValueKind == JsonValueKind.Object && settings.TryGetProperty(property, out JsonElement value)
            ? value.GetInt32()
            : defaultValue;

    private static void ValidateMountedDirectory(string source)
    {
        int separator = source.IndexOf("://", StringComparison.Ordinal);
        if (separator <= 0 || separator == source.Length - 3)
            throw new FormatException("Atlas source must be an explicit mounted asset directory.");
        if (source[..separator].Any(static character =>
                !char.IsLetterOrDigit(character) && character is not ('-' or '_')))
            throw new FormatException("Atlas source contains an invalid mount identifier.");
        string relative = source[(separator + 3)..].Replace('\\', '/');
        if (relative.Contains(':') || relative.Split('/').Any(static segment => segment is ".." or "."))
            throw new FormatException("Atlas source cannot contain traversal segments.");
    }
}
