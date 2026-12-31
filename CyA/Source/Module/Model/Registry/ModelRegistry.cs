using System.Text.Json;
using CyA.Source.Core;
using CyA.Source.Module.Model.Definition;
using TKingEngine.API.Core.Game;

namespace CyA.Source.Module.Model.Registry;

/// <summary>
/// CyA's model content registry: model JSON registration, inheritance resolution, and lifecycle.
/// </summary>
/// <remarks>
/// The model domain owns model definitions and their registration. Inheritance is resolved by
/// <see cref="ResolveAll"/>, which must run before block finalization validates model references.
/// </remarks>
internal sealed class ModelRegistry
{
    private readonly Dictionary<string, (ModelDefinition Definition, ResourceProvenance Provenance)> _entries = new(StringComparer.Ordinal);
    private Dictionary<string, ResolvedModel>? _resolved;
    private bool _isFrozen;

    /// <summary>The number of registered models.</summary>
    public int Count => _entries.Count;

    /// <summary>True once this registry has been frozen.</summary>
    public bool IsFrozen => _isFrozen;

    /// <summary>
    /// Registers a model draft from JSON.
    /// </summary>
    /// <remarks>Expected schema: <c>{"schemaVersion":1,"id":"…","parent":"…","geometry":"cube","faces":{…}}</c>.</remarks>
    public RegistrationResult RegisterModelJson(string json, ResourceProvenance provenance) => Parse(json, provenance, root =>
    {
        string id = IDSwapper.Parse(RequiredString(root, "id"));
        string? parent = root.TryGetProperty("parent", out JsonElement p) ? IDSwapper.Parse(p.GetString()!) : null;
        string? geometry = root.TryGetProperty("geometry", out JsonElement g) ? g.GetString() : null;
        var faces = new Dictionary<ModelFace, ModelFaceDefinition>();
        if (root.TryGetProperty("faces", out JsonElement faceObject))
        {
            foreach (JsonProperty face in faceObject.EnumerateObject())
            {
                if (!Enum.TryParse(face.Name, ignoreCase: true, out ModelFace direction) || !Enum.IsDefined(direction))
                    throw new FormatException($"Unknown face '{face.Name}'.");
                string slot = RequiredString(face.Value, "materialSlot");
                float[] uv = face.Value.GetProperty("uv").EnumerateArray().Select(static x => x.GetSingle()).ToArray();
                if (uv.Length != 4 || uv.Any(static x => !float.IsFinite(x)))
                    throw new FormatException("A face UV must contain four finite values.");
                if (!faces.TryAdd(direction, new ModelFaceDefinition(slot, uv[0], uv[1], uv[2], uv[3])))
                    throw new FormatException($"Duplicate face '{face.Name}'.");
            }
        }
        return Register(new ModelDefinition(id, parent, geometry, faces), provenance);
    });

    /// <summary>
    /// Registers a model definition.
    /// </summary>
    /// <returns>A failed result when the registry is frozen, the ID is invalid, or the ID is already taken.</returns>
    public RegistrationResult Register(ModelDefinition definition, ResourceProvenance provenance)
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

    /// <summary>Tries to look up a model definition by its canonical identifier.</summary>
    public bool TryGet(string id, out ModelDefinition definition)
    {
        if (_entries.TryGetValue(id, out var entry)) { definition = entry.Definition; return true; }
        definition = null!;
        return false;
    }

    /// <summary>
    /// Resolves inheritance for every registered model. Must run before block finalization.
    /// </summary>
    /// <returns>A failed result with a <c>model.*</c> diagnostic when a model is missing, cyclic, or incomplete.</returns>
    public RegistrationResult ResolveAll()
    {
        ModelResolver resolver = new(this);
        var resolved = new Dictionary<string, ResolvedModel>(StringComparer.Ordinal);
        foreach (var entry in _entries)
        {
            if (!resolver.TryResolve(entry.Key, out ResolvedModel model, out RegistryDiagnostic? diagnostic))
                return RegistrationResult.Failure(diagnostic!.Code, diagnostic.Message);
            resolved.Add(entry.Key, model);
        }
        _resolved = resolved;
        return RegistrationResult.Success;
    }

    /// <summary>Tries to fetch a resolved model with inherited faces applied.</summary>
    public bool TryGetResolved(string id, out ResolvedModel model)
    {
        model = null!;
        return _resolved is not null && _resolved.TryGetValue(id, out model!);
    }

    /// <summary>Returns a deterministic snapshot of all registered models, ordered by identifier.</summary>
    public IEnumerable<ModelDefinition> GetEntries()
        => _entries
            .OrderBy(static entry => entry.Key, StringComparer.Ordinal)
            .Select(static entry => entry.Value.Definition);

    /// <summary>Freezes the registry; further registrations are rejected.</summary>
    public void Freeze() => _isFrozen = true;

    /// <summary>Registers the engine base model and the game block model.</summary>
    public void RegisterContent(IGameContext game)
    {
        ArgumentNullException.ThrowIfNull(game);
        RegisterContent(game, "engine://models/blocks/cube_all.json", "tke");
        RegisterContent(game, "game://models/blocks/grass_block.json", "createyouradventure");
    }

    private void RegisterContent(IGameContext game, string path, string provider)
    {
        RegistrationResult result = RegisterModelJson(game.Assets.LoadText(path), new ResourceProvenance(provider, path));
        if (!result.Succeeded)
            throw new InvalidOperationException($"Content registration failed: {result.Diagnostic?.Code}: {result.Diagnostic?.Message}");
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
}