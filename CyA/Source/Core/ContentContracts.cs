namespace CyA.Source.Core;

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
/// <param name="Succeeded">True when the registration succeeded.</param>
/// <param name="Diagnostic">The failure diagnostic; null on success.</param>
public sealed record RegistrationResult(bool Succeeded, RegistryDiagnostic? Diagnostic)
{
    /// <summary>The shared result instance for a successful registration.</summary>
    public static RegistrationResult Success { get; } = new(true, null);

    /// <summary>Creates a failed result carrying the given diagnostic.</summary>
    public static RegistrationResult Failure(string code, string message) => new(false, new RegistryDiagnostic(code, message));
}