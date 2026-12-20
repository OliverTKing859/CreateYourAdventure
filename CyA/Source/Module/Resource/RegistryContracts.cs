namespace CyA.Source.Module.Resource;

/// <summary>
/// Identifies the provider and source of a registered content definition.
/// </summary>
/// <param name="Provider">The namespace or provider that authored the definition.</param>
/// <param name="Source">The asset path the definition was loaded from.</param>
public sealed record ResourceProvenance(string Provider, string Source);

/// <summary>
/// A diagnostic describing why a content registration or finalization failed.
/// </summary>
/// <param name="Code">A stable, machine-readable diagnostic code.</param>
/// <param name="Message">A human-readable description of the failure.</param>
public sealed record RegistryDiagnostic(string Code, string Message);

/// <summary>
/// The outcome of a content registration step.
/// </summary>
public sealed record RegistrationResult(bool Succeeded, RegistryDiagnostic? Diagnostic)
{
    /// <summary>The shared result instance for a successful registration.</summary>
    public static RegistrationResult Success { get; } = new(true, null);

    /// <summary>Creates a failed result carrying the given diagnostic.</summary>
    public static RegistrationResult Failure(string code, string message) => new(false, new RegistryDiagnostic(code, message));
}

/// <summary>
/// A registered resource definition together with its canonical identifier.
/// </summary>
/// <typeparam name="T">The definition type.</typeparam>
/// <param name="Id">The canonical resource identifier.</param>
/// <param name="Definition">The immutable resource definition.</param>
public sealed record ResourceDefinitionEntry<T>(ResourceId Id, T Definition) where T : class;

/// <summary>
/// A read-only view over registered definitions of one resource type.
/// </summary>
/// <typeparam name="T">The definition type.</typeparam>
public interface IReadOnlyResourceRegistry<T> where T : class
{
    /// <summary>Tries to look up a definition by its canonical identifier.</summary>
    bool TryGet(ResourceId id, out T definition);

    /// <summary>Returns a deterministic snapshot of all registered definitions, ordered by identifier.</summary>
    IEnumerable<ResourceDefinitionEntry<T>> GetEntries();

    /// <summary>The number of registered definitions.</summary>
    int Count { get; }
}