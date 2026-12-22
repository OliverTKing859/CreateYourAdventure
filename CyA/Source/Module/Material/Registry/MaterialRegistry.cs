using System.Text.Json;
using CyA.Source.Core;
using CyA.Source.Module.Material.Definition;
using TKingEngine.API.Core.Game;

namespace CyA.Source.Module.Material.Registry;

/// <summary>
/// CyA's material content registry: material JSON registration and lifecycle.
/// </summary>
/// <remarks>
/// The material domain owns material definitions and their registration. Texture slot
/// references are material-domain data; their validation against the texture registry is not
/// performed here.
/// </remarks>
internal sealed class MaterialRegistry
{
    private readonly Dictionary<string, (MaterialDefinition Definition, ResourceProvenance Provenance)> _entries = new(StringComparer.Ordinal);
    private bool _isFrozen;

    /// <summary>The number of registered materials.</summary>
    public int Count => _entries.Count;

    /// <summary>True once this registry has been frozen.</summary>
    public bool IsFrozen => _isFrozen;

    /// <summary>
    /// Registers a material definition from JSON.
    /// </summary>
    /// <remarks>
    /// Expected schema: <c>{"schemaVersion":1,"id":"…","renderLayer":"opaque","textures":{"albedo":"…"}}</c>.
    /// Materials must use the opaque render layer and declare an albedo texture.
    /// </remarks>
    public RegistrationResult RegisterMaterialJson(string json, ResourceProvenance provenance) => Parse(json, provenance, root =>
    {
        string id = IDSwapper.Parse(RequiredString(root, "id"));
        var material = new MaterialDefinition(id, RequiredString(root, "renderLayer"), ReadIds(root, "textures"));
        if (material.RenderLayer != "opaque" || !material.Textures.ContainsKey("albedo"))
            throw new FormatException("Initial materials require the opaque render layer and an albedo texture.");
        return Register(material, provenance);
    });

    /// <summary>
    /// Registers a material definition.
    /// </summary>
    /// <returns>A failed result when the registry is frozen, the ID is invalid, or the ID is already taken.</returns>
    public RegistrationResult Register(MaterialDefinition definition, ResourceProvenance provenance)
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

    /// <summary>Tries to look up a material definition by its canonical identifier.</summary>
    public bool TryGet(string id, out MaterialDefinition definition)
    {
        if (_entries.TryGetValue(id, out var entry)) { definition = entry.Definition; return true; }
        definition = null!;
        return false;
    }

    /// <summary>Returns a deterministic snapshot of all registered materials, ordered by identifier.</summary>
    public IEnumerable<MaterialDefinition> GetEntries()
        => _entries
            .OrderBy(static entry => entry.Key, StringComparer.Ordinal)
            .Select(static entry => entry.Value.Definition);

    /// <summary>Freezes the registry; further registrations are rejected.</summary>
    public void Freeze() => _isFrozen = true;

    /// <summary>Registers the fixed set of mounted material definitions.</summary>
    public void RegisterContent(IGameContext game)
    {
        ArgumentNullException.ThrowIfNull(game);
        foreach (string name in new[] { "stone", "dirt", "grass_top", "grass_side" })
        {
            string path = $"game://materials/blocks/{name}.json";
            RegistrationResult result = RegisterMaterialJson(game.Assets.LoadText(path), new ResourceProvenance("createyouradventure", path));
            if (!result.Succeeded)
                throw new InvalidOperationException($"Content registration failed: {result.Diagnostic?.Code}: {result.Diagnostic?.Message}");
        }
    }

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

    private static Dictionary<string, string> ReadIds(JsonElement root, string name)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (root.TryGetProperty(name, out JsonElement obj))
            foreach (JsonProperty property in obj.EnumerateObject())
                values.Add(property.Name, IDSwapper.Parse(property.Value.GetString()!));
        return values;
    }
}