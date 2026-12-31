using CyA.Source.Core;
using CyA.Source.Module.Atlas.Definition;
using TKingEngine.API.Core.Game;
using TKingEngine.API.Module.Assets;

namespace CyA.Source.Module.Atlas.Registry;

/// <summary>
/// CyA's atlas content registry: atlas definition registration and lifecycle.
/// </summary>
/// <remarks>
/// The atlas domain owns atlas definitions and their registration; atlases are game content,
/// not engine concepts.
/// </remarks>
internal sealed class AtlasRegistry
{
    private readonly Dictionary<string, (AtlasDefinition Definition, ResourceProvenance Provenance)> _entries = new(StringComparer.Ordinal);
    private bool _isFrozen;

    /// <summary>The number of registered atlas definitions.</summary>
    public int Count => _entries.Count;

    /// <summary>True once this registry has been frozen.</summary>
    public bool IsFrozen => _isFrozen;

    /// <summary>
    /// Registers an atlas definition.
    /// </summary>
    /// <returns>A failed result when the registry is frozen or the ID is already taken.</returns>
    public RegistrationResult Register(AtlasDefinition definition, ResourceProvenance provenance)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(provenance);
        if (_isFrozen) return RegistrationResult.Failure("registry.frozen", "The registry is frozen.");
        if (_entries.TryGetValue(definition.Id, out var previous))
            return RegistrationResult.Failure("registry.duplicate", $"'{definition.Id}' from '{provenance.Source}' is already registered by '{previous.Provenance.Source}'.");
        _entries.Add(definition.Id, (definition, provenance));
        return RegistrationResult.Success;
    }

    /// <summary>Tries to look up an atlas definition by its canonical identifier.</summary>
    public bool TryGet(string id, out AtlasDefinition definition)
    {
        if (_entries.TryGetValue(id, out var entry)) { definition = entry.Definition; return true; }
        definition = null!;
        return false;
    }

    /// <summary>Returns a deterministic snapshot of all registered atlas definitions, ordered by identifier.</summary>
    public IEnumerable<AtlasDefinition> GetEntries()
        => _entries
            .OrderBy(static entry => entry.Key, StringComparer.Ordinal)
            .Select(static entry => entry.Value.Definition);

    /// <summary>Freezes the registry; further registrations are rejected.</summary>
    public void Freeze() => _isFrozen = true;

    /// <summary>Registers every mounted atlas definition through <see cref="AtlasDefinition.RegisterMountedJson"/>.</summary>
    public void RegisterContent(IGameContext game)
    {
        ArgumentNullException.ThrowIfNull(game);
        foreach (MountedAssetFile atlasFile in game.Assets.EnumerateFiles("game://atlases", "*.json"))
        {
            string atlasJson = game.Assets.LoadText(atlasFile.AssetPath);
            RegistrationResult result = AtlasDefinition.RegisterMountedJson(this, atlasJson, atlasFile.AssetPath);
            if (!result.Succeeded)
                throw new InvalidOperationException($"Content registration failed: {result.Diagnostic?.Code}: {result.Diagnostic?.Message}");
        }
    }
}