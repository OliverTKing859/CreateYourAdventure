using System.Text.Json;
using CyA.Source.Core;
using CyA.Source.Module.Texture.Definition;

namespace CyA.Source.Module.Texture.Registry;

/// <summary>
/// CyA's texture content registry: texture JSON registration and lifecycle.
/// </summary>
/// <remarks>
/// The texture domain owns texture definitions and their registration. Asset loading itself
/// stays with the engine; this registry only registers content identities.
/// </remarks>
internal sealed class TextureRegistry
{
    private readonly Dictionary<string, (TextureDefinition Definition, ResourceProvenance Provenance)> _entries = new(StringComparer.Ordinal);
    private bool _isFrozen;

    /// <summary>The number of registered textures.</summary>
    public int Count => _entries.Count;

    /// <summary>True once this registry has been frozen.</summary>
    public bool IsFrozen => _isFrozen;

    /// <summary>
    /// Registers a texture definition from JSON.
    /// </summary>
    /// <remarks>Expected schema: <c>{"schemaVersion":1,"id":"…","asset":"mount://path.png"}</c>.</remarks>
    public RegistrationResult RegisterTextureJson(string json, ResourceProvenance provenance) => Parse(json, provenance, root =>
    {
        string id = IDSwapper.Parse(RequiredString(root, "id"));
        string path = RequiredString(root, "asset");
        if (!path.Contains("://", StringComparison.Ordinal))
            throw new FormatException("A texture asset requires an explicit mount path.");
        return Register(new TextureDefinition(id, path), provenance);
    });

    /// <summary>
    /// Registers a texture definition.
    /// </summary>
    /// <returns>A failed result when the registry is frozen, the ID is invalid, or the ID is already taken.</returns>
    public RegistrationResult Register(TextureDefinition definition, ResourceProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(provenance);
        if (_isFrozen) return RegistrationResult.Failure("registry.frozen", "The registry is frozen.");
        if (!IDSwapper.TryParse(definition.Id, out _)) return RegistrationResult.Failure("resource.invalid_id", "A valid resource ID is required.");
        if (_entries.TryGetValue(definition.Id, out var previous))
            return RegistrationResult.Failure("registry.duplicate", $"'{definition.Id}' from '{provenance.Source}' is already registered by '{previous.Provenance.Source}'.");
        _entries.Add(definition.Id, (definition, provenance));
        return RegistrationResult.Success;
    }

    /// <summary>Tries to look up a texture definition by its canonical identifier.</summary>
    public bool TryGet(string id, out TextureDefinition definition)
    {
        if (_entries.TryGetValue(id, out var entry)) { definition = entry.Definition; return true; }
        definition = null!;
        return false;
    }

    /// <summary>Returns a deterministic snapshot of all registered textures, ordered by identifier.</summary>
    public IEnumerable<TextureDefinition> GetEntries()
        => _entries
            .OrderBy(static entry => entry.Key, StringComparer.Ordinal)
            .Select(static entry => entry.Value.Definition);

    /// <summary>Freezes the registry; further registrations are rejected.</summary>
    public void Freeze() => _isFrozen = true;

    private RegistrationResult Parse(string json, ResourceProvenance provenance, Func<JsonElement, RegistrationResult> parse)
    {
        ArgumentNullException.ThrowIfNull(provenance);
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (document.RootElement.GetProperty("schemaVersion").GetInt32() != 1)
                throw new FormatException("Unsupported schema version.");
            return parse(document.RootElement);
        }
        catch (Exception exception) when (
            exception is JsonException or FormatException or InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            return RegistrationResult.Failure("content.invalid", $"'{provenance.Source}': {exception.Message}");
        }
    }

    private static string RequiredString(JsonElement root, string name)
    {
        string? value = root.GetProperty(name).GetString();
        return !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new FormatException($"'{name}' must be a non-empty string.");
    }
}