using System.Text.Json;
using CyA.Source.Core;
using CyA.Source.Module.Block.Definition;
using CyA.Source.Module.Block.Identification.Runtime;
using CyA.Source.Module.Block.RenderType;
using CyA.Source.Module.Block.Shape;
using CyA.Source.Module.Material.Registry;
using CyA.Source.Module.Model.Definition;
using CyA.Source.Module.Model.Registry;
using TKingEngine.API.Core.Game;

namespace CyA.Source.Module.Block.Registry;

/// <summary>
/// CyA's block registry. Owns block JSON registration, air validation, and dense runtime block
/// handles assigned during finalization.
/// </summary>
/// <remarks>
/// <para>
/// Runtime IDs come from this registry's <see cref="IDSwapper"/>: the air block is registered
/// first, pinning it to runtime ID 0; every other block receives the next ID in ordinal
/// identifier order. Handles are only valid for the generation that produced them.
/// </para>
/// <para>
/// <see cref="Finalize"/> validates every block's model and material references against the
/// injected model and material registries; model inheritance must already be resolved
/// (<see cref="ModelRegistry.ResolveAll"/>) before finalization runs.
/// </para>
/// </remarks>
internal sealed class BlockRegistry
{
    private const int Capacity = ushort.MaxValue + 1;

    private readonly Dictionary<string, (BlockDefinition Definition, ResourceProvenance Provenance)> _definitions = new(StringComparer.Ordinal);
    private readonly IDSwapper _ids = new();
    private readonly Dictionary<string, BlockRuntimeId> _runtimeIds = [];
    private BlockDefinition[]? _byRuntimeId;
    private bool _isFrozen;

    /// <summary>The number of registered blocks.</summary>
    public int Count => _definitions.Count;

    /// <summary>True once finalization has frozen this registry.</summary>
    public bool IsFrozen => _isFrozen;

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
        string id = IDSwapper.Parse(RequiredString(root, "id"));
        JsonElement props = root.GetProperty("properties");
        var slots = ReadIds(root, "materials");
        string? model = root.TryGetProperty("model", out JsonElement m) ? IDSwapper.Parse(m.GetString()!) : null;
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
        if ((block.RenderType == BlockRenderType.Custom) != (block.Model is not null))
            throw new FormatException("Model-rendered blocks require a model; invisible blocks must not have one.");
        return Register(block, provenance);
    });

    /// <summary>
    /// Registers a block definition.
    /// </summary>
    /// <returns>A failed result when the registry is frozen, the ID is invalid, or the ID is already taken.</returns>
    public RegistrationResult Register(BlockDefinition definition, ResourceProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(provenance);
        if (_isFrozen) return RegistrationResult.Failure("registry.frozen", "The registry is frozen.");
        if (!IDSwapper.TryParse(definition.Id, out _)) return RegistrationResult.Failure("resource.invalid_id", "A valid resource ID is required.");
        if (_definitions.TryGetValue(definition.Id, out var previous))
            return RegistrationResult.Failure("registry.duplicate", $"'{definition.Id}' from '{provenance.Source}' is already registered by '{previous.Provenance.Source}'.");
        _definitions.Add(definition.Id, (definition, provenance));
        return RegistrationResult.Success;
    }

    /// <summary>Tries to look up a block definition by its canonical identifier.</summary>
    public bool TryGet(string id, out BlockDefinition definition)
    {
        if (_definitions.TryGetValue(id, out var entry)) { definition = entry.Definition; return true; }
        definition = null!;
        return false;
    }

    /// <summary>
    /// Tries to map a canonical identifier to its runtime handle. Only available after finalization.
    /// </summary>
    public bool TryGetRuntimeId(string id, out BlockRuntimeId runtimeId)
        => _runtimeIds.TryGetValue(id, out runtimeId);

    /// <summary>Resolves a canonical identifier to its runtime handle; throws when the block was not registered.</summary>
    public ushort RequireRuntimeId(string id)
        => TryGetRuntimeId(id, out BlockRuntimeId runtimeId)
            ? runtimeId.Value
            : throw new InvalidOperationException($"Block '{id}' was not registered.");

    /// <summary>Tries to look up a block definition by its runtime handle.</summary>
    public bool TryGet(BlockRuntimeId runtimeId, out BlockDefinition definition)
    {
        if (_byRuntimeId is not null && runtimeId.Value < _byRuntimeId.Length)
        {
            definition = _byRuntimeId[runtimeId.Value];
            return true;
        }
        definition = null!;
        return false;
    }

    /// <summary>
    /// Validates the air block, validates block references, and assigns dense runtime IDs. Air is
    /// pinned to ID 0; all other blocks are assigned in ordinal identifier order. Model
    /// inheritance must already be resolved via <see cref="ModelRegistry.ResolveAll"/>.
    /// </summary>
    /// <param name="airId">The canonical identifier of the air block; air is pinned to runtime ID 0.</param>
    /// <param name="models">The model registry providing resolved models for reference validation.</param>
    /// <param name="materials">The material registry providing material existence validation.</param>
    /// <returns>A failed result when air, a model reference, or a material reference is invalid.</returns>
    public RegistrationResult Finalize(string airId, ModelRegistry models, MaterialRegistry materials)
    {
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(materials);
        if (_isFrozen) return RegistrationResult.Failure("registry.frozen", "The registry is frozen.");
        if (Count == 0) return RegistrationResult.Failure("block.air_missing", $"Air block '{airId}' is not registered.");

        foreach (var entry in _definitions.Values)
        {
            BlockDefinition block = entry.Definition;
            if (block.Model is not { } modelId) continue;
            if (!models.TryGetResolved(modelId, out ResolvedModel? model))
                return RegistrationResult.Failure("block.model_missing", $"Block '{block.Id}' refers to missing model '{modelId}'.");
            foreach (var face in model!.Faces.Values)
            {
                if (!block.Materials.TryGetValue(face.MaterialSlot, out string? materialId))
                    return RegistrationResult.Failure("block.slot_missing", $"Block '{block.Id}' has no material slot '{face.MaterialSlot}'.");
                if (!materials.TryGet(materialId!, out _))
                    return RegistrationResult.Failure("block.material_missing", $"Block '{block.Id}' refers to missing material '{materialId}'.");
            }
        }

        if (!_definitions.TryGetValue(airId, out var airEntry))
            return RegistrationResult.Failure("block.air_missing", $"Air block '{airId}' is not registered.");
        BlockDefinition air = airEntry.Definition;
        if (air.RenderType != BlockRenderType.Invisible || air.Solid || air.Opaque
            || air.Occlusion != "none" || air.Collision != CollisionShape.None || !air.Replaceable)
            return RegistrationResult.Failure("block.air_invalid", $"Air block '{airId}' must be invisible, non-solid, non-occluding, non-colliding, and replaceable.");
        if (Count > Capacity)
            return RegistrationResult.Failure("block.capacity", $"{Count} blocks exceed the runtime capacity of {Capacity}.");

        var byRuntimeId = new BlockDefinition[Count];
        BlockRuntimeId airRuntimeId = new(_ids.Register(airId)); // Air is pinned to runtime ID 0.
        _runtimeIds[airId] = airRuntimeId;
        byRuntimeId[0] = air;
        int next = 1;
        foreach (var entry in _definitions.Where(e => e.Key != airId).OrderBy(e => e.Key, StringComparer.Ordinal))
        {
            BlockRuntimeId runtimeId = new(_ids.Register(entry.Key));
            _runtimeIds[entry.Key] = runtimeId;
            byRuntimeId[next++] = entry.Value.Definition;
        }
        _byRuntimeId = byRuntimeId;
        _isFrozen = true;
        return RegistrationResult.Success;
    }

    /// <summary>Registers the fixed set of mounted block definitions.</summary>
    public void RegisterContent(IGameContext game)
    {
        ArgumentNullException.ThrowIfNull(game);
        foreach (string name in new[] { "air", "stone", "dirt", "grass_block" })
        {
            string path = $"game://blocks/{name}.json";
            RegistrationResult result = RegisterBlockJson(game.Assets.LoadText(path), new ResourceProvenance("createyouradventure", path));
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