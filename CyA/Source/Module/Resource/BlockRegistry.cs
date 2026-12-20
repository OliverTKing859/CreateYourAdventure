using CyA.Source.Module.Block;

namespace CyA.Source.Module.Resource;

/// <summary>
/// CyA's block registry. Assigns dense runtime block handles during finalization.
/// </summary>
/// <remarks>
/// <para>
/// Runtime IDs come from this registry's <see cref="IDSwapper"/>: the air block is registered
/// first, pinning it to runtime ID 0; every other block receives the next ID in ordinal
/// identifier order. Handles are only valid for the generation that produced them.
/// </para>
/// </remarks>
internal sealed class BlockRegistry
{
    private const int Capacity = ushort.MaxValue + 1;

    private readonly ResourceRegistry<BlockDefinition> _definitions = new();
    private readonly IDSwapper _ids = new();
    private readonly Dictionary<ResourceId, BlockRuntimeId> _runtimeIds = [];
    private BlockDefinition[]? _byRuntimeId;

    /// <summary>The number of registered blocks.</summary>
    public int Count => _definitions.Count;

    /// <summary>True once finalization has frozen this registry.</summary>
    public bool IsFrozen => _definitions.IsFrozen;

    /// <summary>The raw definition entries, for dependency validation.</summary>
    internal IEnumerable<KeyValuePair<ResourceId, (BlockDefinition Definition, ResourceProvenance Provenance)>> Entries => _definitions.Entries;

    /// <summary>
    /// Registers a block definition.
    /// </summary>
    /// <returns>A failed result when the registry is frozen or the block ID is already taken.</returns>
    public RegistrationResult Register(BlockDefinition definition, ResourceProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return _definitions.Register(definition.Id, definition, provenance);
    }

    /// <summary>Tries to look up a block definition by its canonical identifier.</summary>
    public bool TryGet(ResourceId id, out BlockDefinition definition) => _definitions.TryGet(id, out definition);

    /// <summary>
    /// Tries to map a canonical identifier to its runtime handle. Only available after finalization.
    /// </summary>
    public bool TryGetRuntimeId(ResourceId id, out BlockRuntimeId runtimeId)
        => _runtimeIds.TryGetValue(id, out runtimeId);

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
    /// Validates the air block and assigns dense runtime IDs. Air is pinned to ID 0; all other
    /// blocks are assigned in ordinal identifier order.
    /// </summary>
    /// <returns>A failed result when air is missing, air is invalid, or the capacity is exceeded.</returns>
    public RegistrationResult Finalize(ResourceId airId)
    {
        if (_definitions.IsFrozen) return RegistrationResult.Failure("registry.frozen", "The block registry is already frozen.");
        if (!_definitions.TryGet(airId, out BlockDefinition air))
            return RegistrationResult.Failure("block.air_missing", $"Air block '{airId}' is not registered.");
        if (air.RenderType != BlockRenderType.Invisible || air.Solid || air.Opaque
            || air.Occlusion != "none" || air.Collision != CollisionShape.None || !air.Replaceable)
            return RegistrationResult.Failure("block.air_invalid", $"Air block '{airId}' must be invisible, non-solid, non-occluding, non-colliding, and replaceable.");
        if (Count > Capacity)
            return RegistrationResult.Failure("block.capacity", $"{Count} blocks exceed the runtime capacity of {Capacity}.");

        var byRuntimeId = new BlockDefinition[Count];
        BlockRuntimeId airRuntimeId = new(_ids.Register(airId.ToString())); // Air is pinned to runtime ID 0.
        _runtimeIds[airId] = airRuntimeId;
        byRuntimeId[0] = air;
        int next = 1;
        foreach (var entry in _definitions.Entries.Where(e => e.Key != airId).OrderBy(e => e.Key.ToString(), StringComparer.Ordinal))
        {
            BlockRuntimeId runtimeId = new(_ids.Register(entry.Key.ToString()));
            _runtimeIds[entry.Key] = runtimeId;
            byRuntimeId[next++] = entry.Value.Definition;
        }
        _byRuntimeId = byRuntimeId;
        _definitions.Freeze();
        return RegistrationResult.Success;
    }
}