namespace CyA.Source.Module.Resource;

/// <summary>
/// A canonical, type-independent identifier for a CyA content resource.
/// </summary>
/// <remarks>
/// <para>
/// CyA owns its identifier format independently of the engine. An identifier is a
/// lowercase namespace and a slash-separated path joined by a colon, for example
/// <c>createyouradventure:texture/block/dirt</c>.
/// </para>
/// <para>
/// Namespaces <c>cya</c> and <c>createyouradventure</c> are unified to the canonical
/// namespace <c>createyouradventure</c> on construction, so both spellings denote the
/// same resource.
/// </para>
/// </remarks>
public readonly struct ResourceId : IEquatable<ResourceId>
{
    /// <summary>The canonical namespace CyA uses for its own resources.</summary>
    public const string CanonicalNamespace = "createyouradventure";

    /// <summary>A legacy namespace alias unified onto <see cref="CanonicalNamespace"/>.</summary>
    public const string LegacyNamespace = "cya";

    /// <summary>The (normalized) namespace part of this identifier.</summary>
    public string Namespace { get; }

    /// <summary>The lowercased, slash-separated path part of this identifier.</summary>
    public string Path { get; }

    /// <summary>True when both parts are present; invalid identifiers never leave a parsed value.</summary>
    public bool IsValid => Namespace is not null && Path is not null;

    /// <summary>Creates a validated identifier; the namespace is normalized and both parts lowercased.</summary>
    /// <exception cref="ArgumentException">A part is empty, contains traversal segments, or illegal characters.</exception>
    public ResourceId(string resourceNamespace, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceNamespace);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string ns = NormalizeNamespace(resourceNamespace.ToLowerInvariant());
        string normalizedPath = path.ToLowerInvariant();
        if (!IsPart(ns, false) || !IsPart(normalizedPath, true))
            throw new ArgumentException($"Invalid resource identifier '{resourceNamespace}:{path}'.");
        Namespace = ns;
        Path = normalizedPath;
    }

    /// <summary>Parses a <c>namespace:path</c> string; throws on invalid input.</summary>
    public static ResourceId Parse(string value)
    {
        if (!TryParse(value, out ResourceId id))
            throw new FormatException($"Invalid resource identifier '{value}'. Expected namespace:path.");
        return id;
    }

    /// <summary>Tries to parse a <c>namespace:path</c> string without throwing.</summary>
    public static bool TryParse(string? value, out ResourceId id)
    {
        id = default;
        if (string.IsNullOrEmpty(value)) return false;
        int separator = value.IndexOf(':');
        if (separator <= 0 || separator == value.Length - 1 || value.IndexOf(':', separator + 1) >= 0)
            return false;
        try { id = new ResourceId(value[..separator], value[(separator + 1)..]); return true; }
        catch (ArgumentException) { return false; }
    }

    private static string NormalizeNamespace(string value)
        => value == LegacyNamespace ? CanonicalNamespace : value;

    private static bool IsPart(string value, bool allowSlash)
    {
        foreach (string segment in value.Split('/'))
        {
            if (segment.Length == 0 || segment is "." or "..") return false;
            foreach (char c in segment)
                if (!(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-' or '.')) return false;
        }
        return allowSlash || !value.Contains('/');
    }

    /// <summary>Value equality; identifiers are usable as dictionary keys.</summary>
    public bool Equals(ResourceId other) => Namespace == other.Namespace && Path == other.Path;
    public override bool Equals(object? obj) => obj is ResourceId other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Namespace, Path);
    public static bool operator ==(ResourceId left, ResourceId right) => left.Equals(right);
    public static bool operator !=(ResourceId left, ResourceId right) => !left.Equals(right);
    public override string ToString() => IsValid ? $"{Namespace}:{Path}" : string.Empty;
}