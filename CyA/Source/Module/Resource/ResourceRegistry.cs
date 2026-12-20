namespace CyA.Source.Module.Resource;

/// <summary>
/// Common freeze operation for typed registries, used when content is finalized.
/// </summary>
internal interface IFreezableRegistry
{
    /// <summary>Freezes the registry; further registrations are rejected.</summary>
    void Freeze();
}

/// <summary>
/// A CyA-local registry of typed content definitions.
/// </summary>
/// <remarks>
/// Mutable during content registration and read-only after finalization. Duplicate identifiers
/// are rejected; the first registration wins.
/// </remarks>
/// <typeparam name="T">The definition type.</typeparam>
internal sealed class ResourceRegistry<T> : IReadOnlyResourceRegistry<T>, IFreezableRegistry where T : class
{
    private readonly Dictionary<ResourceId, (T Definition, ResourceProvenance Provenance)> _entries = new();

    /// <summary>The number of registered definitions.</summary>
    public int Count => _entries.Count;

    /// <summary>True once the registry has been frozen by content finalization.</summary>
    public bool IsFrozen { get; private set; }

    /// <summary>The raw entries including provenance, for diagnostics and inheritance resolution.</summary>
    internal IEnumerable<KeyValuePair<ResourceId, (T Definition, ResourceProvenance Provenance)>> Entries => _entries;

    /// <summary>
    /// Registers a definition under a canonical identifier.
    /// </summary>
    /// <returns>A failed result when the registry is frozen, the ID is invalid, or the ID is already taken.</returns>
    public RegistrationResult Register(ResourceId id, T definition, ResourceProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(provenance);
        if (IsFrozen) return RegistrationResult.Failure("registry.frozen", "The registry is frozen.");
        if (!id.IsValid) return RegistrationResult.Failure("resource.invalid_id", "A valid resource ID is required.");
        if (_entries.TryGetValue(id, out var previous))
            return RegistrationResult.Failure("registry.duplicate", $"'{id}' from '{provenance.Source}' is already registered by '{previous.Provenance.Source}'.");
        _entries.Add(id, (definition, provenance));
        return RegistrationResult.Success;
    }

    /// <summary>Tries to look up a definition by its canonical identifier.</summary>
    public bool TryGet(ResourceId id, out T definition)
    {
        if (_entries.TryGetValue(id, out var entry)) { definition = entry.Definition; return true; }
        definition = null!;
        return false;
    }

    /// <summary>Tries to look up the provenance a definition was registered with.</summary>
    public bool TryGetProvenance(ResourceId id, out ResourceProvenance provenance)
    {
        if (_entries.TryGetValue(id, out var entry)) { provenance = entry.Provenance; return true; }
        provenance = null!;
        return false;
    }

    /// <summary>Returns a deterministic snapshot of all registered definitions, ordered by identifier.</summary>
    public IEnumerable<ResourceDefinitionEntry<T>> GetEntries()
        => _entries
            .OrderBy(static entry => entry.Key.ToString(), StringComparer.Ordinal)
            .Select(static entry => new ResourceDefinitionEntry<T>(entry.Key, entry.Value.Definition));

    /// <summary>Freezes the registry; further registrations are rejected.</summary>
    public void Freeze() => IsFrozen = true;
}