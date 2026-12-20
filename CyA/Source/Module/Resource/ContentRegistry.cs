using System.Text.Json;
using CyA.Source.Module.Block;

namespace CyA.Source.Module.Resource;

/// <summary>
/// CyA's own content registration session.
/// </summary>
/// <remarks>
/// <para>
/// CyA owns its game-domain content system: typed definitions are loaded from JSON documents,
/// validated for dependencies, and published as runtime identifiers by <see cref="Finalize"/>.
/// Asset loading itself stays with the engine; this registry only registers content.
/// </para>
/// <para>
/// Registration order does not matter; finalization resolves model inheritance, validates every
/// block's model and material references, pins the air block to runtime ID 0, and assigns all
/// remaining block runtime IDs in ordinal identifier order.
/// </para>
/// </remarks>
internal sealed class ContentRegistry
{
    private readonly BlockRegistry _blocks = new();
    private readonly ResourceRegistry<MaterialDefinition> _materials = new();
    private readonly ResourceRegistry<ModelDefinition> _models = new();
    private readonly ResourceRegistry<TextureDefinition> _textures = new();
    private readonly Dictionary<Type, object> _customResources = [];
    private bool _isFinalized;
    private Dictionary<ResourceId, ResolvedModel>? _resolvedModels;

    /// <summary>The block registry of this session.</summary>
    public BlockRegistry Blocks => _blocks;

    /// <summary>The material registry of this session.</summary>
    public ResourceRegistry<MaterialDefinition> Materials => _materials;

    /// <summary>The texture registry of this session.</summary>
    public ResourceRegistry<TextureDefinition> Textures => _textures;

    /// <summary>
    /// Registers a texture definition from JSON.
    /// </summary>
    /// <remarks>Expected schema: <c>{"schemaVersion":1,"id":"…","asset":"mount://path.png"}</c>.</remarks>
    public RegistrationResult RegisterTextureJson(string json, ResourceProvenance provenance) => Parse(json, provenance, root =>
    {
        ResourceId id = Id(root, "id");
        string path = RequiredString(root, "asset");
        if (!path.Contains("://", StringComparison.Ordinal))
            throw new FormatException("A texture asset requires an explicit mount path.");
        return _textures.Register(id, new TextureDefinition(id, path), provenance);
    });

    /// <summary>
    /// Registers a material definition from JSON.
    /// </summary>
    /// <remarks>
    /// Expected schema: <c>{"schemaVersion":1,"id":"…","renderLayer":"opaque","textures":{"albedo":"…"}}}</c>.
    /// Materials must use the opaque render layer and declare an albedo texture.
    /// </remarks>
    public RegistrationResult RegisterMaterialJson(string json, ResourceProvenance provenance) => Parse(json, provenance, root =>
    {
        ResourceId id = Id(root, "id");
        var material = new MaterialDefinition(id, RequiredString(root, "renderLayer"), ReadIds(root, "textures"));
        if (material.RenderLayer != "opaque" || !material.Textures.ContainsKey("albedo"))
            throw new FormatException("Initial materials require the opaque render layer and an albedo texture.");
        return _materials.Register(id, material, provenance);
    });

    /// <summary>
    /// Registers a model draft from JSON.
    /// </summary>
    /// <remarks>
    /// Expected schema: <c>{"schemaVersion":1,"id":"…","parent":"…","geometry":"cube","faces":{…}}</c>.
    /// Face keys are <c>up</c>, <c>down</c>, <c>north</c>, <c>south</c>, <c>east</c>, and <c>west</c>;
    /// each face declares a <c>materialSlot</c> and a four-value <c>uv</c> rectangle.
    /// </remarks>
    public RegistrationResult RegisterModelJson(string json, ResourceProvenance provenance) => Parse(json, provenance, root =>
    {
        ResourceId id = Id(root, "id");
        ResourceId? parent = root.TryGetProperty("parent", out JsonElement p) ? ResourceId.Parse(p.GetString()!) : null;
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
        return _models.Register(id, new ModelDefinition(id, parent, geometry, faces), provenance);
    });

    /// <summary>
    /// Registers a block definition from JSON.
    /// </summary>
    /// <remarks>
    /// Expected schema: <c>{"schemaVersion":1,"id":"…","properties":{…},"model":"…","materials":{…}}</c>.
    /// The JSON vocabulary <c>"none"</c>/<c>"model"</c> for render maps to CyA's
    /// <see cref="BlockRenderType"/> enum and <c>"none"</c>/<c>"full"</c> for collision maps to
    /// <see cref="CollisionShape"/>; occlusion accepts <c>"full"</c> and <c>"none"</c>.
    /// </remarks>
    public RegistrationResult RegisterBlockJson(string json, ResourceProvenance provenance) => Parse(json, provenance, root =>
    {
        ResourceId id = Id(root, "id");
        JsonElement props = root.GetProperty("properties");
        var slots = ReadIds(root, "materials");
        ResourceId? model = root.TryGetProperty("model", out JsonElement m) ? ResourceId.Parse(m.GetString()!) : null;
        string render = RequiredString(props, "render");
        string collision = RequiredString(props, "collision");
        string occlusion = RequiredString(props, "occlusion");
        if (render is not ("model" or "none") || collision is not ("full" or "none") || occlusion is not ("full" or "none"))
            throw new FormatException("Unsupported block render, collision, or occlusion value.");
        var block = new BlockDefinition(id, props.GetProperty("solid").GetBoolean(), props.GetProperty("opaque").GetBoolean(),
            props.GetProperty("replaceable").GetBoolean(),
            render == "model" ? BlockRenderType.Custom : BlockRenderType.Invisible,
            collision == "full" ? CollisionShape.Full : CollisionShape.None,
            occlusion, model, slots);
        if ((block.RenderType == BlockRenderType.Custom) != block.Model.HasValue)
            throw new FormatException("Model-rendered blocks require a model; invisible blocks must not have one.");
        return _blocks.Register(block, provenance);
    });

    /// <summary>
    /// Registers a game-owned typed resource, for example an atlas definition.
    /// </summary>
    /// <typeparam name="T">The definition type.</typeparam>
    /// <returns>A failed result when the session is finalized or the ID is already taken.</returns>
    public RegistrationResult RegisterCustom<T>(ResourceId id, T definition, ResourceProvenance provenance) where T : class
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(provenance);
        if (_isFinalized) return RegistrationResult.Failure("registry.frozen", "Content is already finalized.");
        return GetOrCreateCustomRegistry<T>().Register(id, definition, provenance);
    }

    /// <summary>
    /// Returns the read-only registry for a custom resource type registered in this session.
    /// </summary>
    /// <exception cref="InvalidOperationException">No custom content of this type was registered.</exception>
    public IReadOnlyResourceRegistry<T> GetCustomResources<T>() where T : class
    {
        if (_customResources.TryGetValue(typeof(T), out object? registry))
            return (ResourceRegistry<T>)registry;
        throw new InvalidOperationException($"No custom content of type '{typeof(T).FullName}' has been registered.");
    }

    /// <summary>
    /// Resolves model inheritance, validates block dependencies, and publishes runtime IDs.
    /// </summary>
    /// <param name="airId">The canonical identifier of the air block; air is pinned to runtime ID 0.</param>
    /// <returns>A failed result when a model, material, or the air block is invalid.</returns>
    public RegistrationResult Finalize(ResourceId airId)
    {
        if (_blocks.Count == 0) return RegistrationResult.Failure("block.air_missing", $"Air block '{airId}' is not registered.");
        var resolver = new ModelResolver(_models);
        var models = new Dictionary<ResourceId, ResolvedModel>();
        foreach (var entry in _models.Entries)
        {
            if (!resolver.TryResolve(entry.Key, out var model, out var diagnostic))
                return RegistrationResult.Failure(diagnostic!.Code, diagnostic.Message);
            models.Add(entry.Key, model);
        }
        foreach (var entry in _blocks.Entries)
        {
            BlockDefinition block = entry.Value.Definition;
            if (block.Model is not ResourceId modelId) continue;
            models.TryGetValue(modelId, out ResolvedModel? model);
            if (model is null)
                return RegistrationResult.Failure("block.model_missing", $"Block '{block.Id}' refers to missing model '{modelId}'.");
            foreach (var face in model.Faces.Values)
            {
                if (!block.Materials.TryGetValue(face.MaterialSlot, out ResourceId materialId))
                    return RegistrationResult.Failure("block.slot_missing", $"Block '{block.Id}' has no material slot '{face.MaterialSlot}'.");
                if (!_materials.TryGet(materialId, out _))
                    return RegistrationResult.Failure("block.material_missing", $"Block '{block.Id}' refers to missing material '{materialId}'.");
            }
        }
        RegistrationResult result = _blocks.Finalize(airId);
        if (!result.Succeeded) return result;
        _materials.Freeze();
        _models.Freeze();
        _textures.Freeze();
        foreach (object registry in _customResources.Values)
            ((IFreezableRegistry)registry).Freeze();
        _resolvedModels = models;
        _isFinalized = true;
        return RegistrationResult.Success;
    }

    /// <summary>
    /// Tries to fetch a finalized model with inherited faces applied.
    /// </summary>
    public bool TryGetResolvedModel(ResourceId id, out ResolvedModel model)
    {
        model = null!;
        return _resolvedModels is not null && _resolvedModels.TryGetValue(id, out model!);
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

    private ResourceRegistry<T> GetOrCreateCustomRegistry<T>() where T : class
    {
        if (_customResources.TryGetValue(typeof(T), out object? registry))
            return (ResourceRegistry<T>)registry;
        ResourceRegistry<T> created = new();
        _customResources.Add(typeof(T), created);
        return created;
    }

    private static string RequiredString(JsonElement root, string name)
    {
        string? value = root.GetProperty(name).GetString();
        return !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new FormatException($"'{name}' must be a non-empty string.");
    }

    private static ResourceId Id(JsonElement root, string name) => ResourceId.Parse(RequiredString(root, name));

    private static Dictionary<string, ResourceId> ReadIds(JsonElement root, string name)
    {
        var values = new Dictionary<string, ResourceId>(StringComparer.Ordinal);
        if (root.TryGetProperty(name, out JsonElement obj))
            foreach (JsonProperty property in obj.EnumerateObject())
                values.Add(property.Name, ResourceId.Parse(property.Value.GetString()!));
        return values;
    }
}