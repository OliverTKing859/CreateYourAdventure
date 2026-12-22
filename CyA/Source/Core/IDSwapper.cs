using System.Diagnostics.CodeAnalysis;

namespace CyA.Source.Core;

/// <summary>
/// CyA's unified content identity and runtime ID system.
/// </summary>
/// <remarks>
/// <para>
/// Identity: a content identity is a lowercase namespace and a slash-separated path joined by a
/// colon, for example <c>createyouradventure:texture/block/dirt</c>. Namespaces <c>cya</c> and
/// <c>createyouradventure</c> are unified to the canonical namespace
/// <c>createyouradventure</c>, so both spellings denote the same resource. The canonical
/// identifier string is the identity's canonical representation and is usable as a dictionary
/// key (ordinal value equality).
/// </para>
/// <para>
/// Runtime IDs: each <see cref="IDSwapper"/> instance is a bidirectional mapper between
/// canonical identities and dense <see cref="ushort"/> runtime IDs. IDs are assigned in
/// deterministic registration order: the first registered identity receives 0, the next
/// receives 1, and so on. Consumers such as the block registry reserve key 0 for air by
/// registering air first during finalization.
/// </para>
/// </remarks>
public sealed class IDSwapper
{
    /// <summary>The canonical namespace CyA uses for its own resources.</summary>
    public const string CanonicalNamespace = "createyouradventure";

    /// <summary>A legacy namespace alias unified onto <see cref="CanonicalNamespace"/>.</summary>
    public const string LegacyNamespace = "cya";

    // ════════════════════════════════════════════════════════════
    // IDENTITY
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Canonicalizes a <c>namespace:path</c> identifier; throws on invalid input.
    /// </summary>
    /// <exception cref="FormatException">The value is not a valid namespaced identifier.</exception>
    public static string Parse(string value)
        => TryParse(value, out string canonical)
            ? canonical
            : throw new FormatException($"Invalid resource identifier '{value}'. Expected namespace:path.");

    /// <summary>
    /// Tries to canonicalize a <c>namespace:path</c> identifier without throwing.
    /// </summary>
    /// <param name="value">The raw identifier.</param>
    /// <param name="canonical">The normalized canonical identifier; empty when parsing failed.</param>
    /// <returns>True when the value is a valid namespaced identifier.</returns>
    public static bool TryParse(string? value, out string canonical)
    {
        canonical = string.Empty;
        if (string.IsNullOrEmpty(value)) return false;
        int separator = value.IndexOf(':');
        if (separator <= 0 || separator == value.Length - 1 || value.IndexOf(':', separator + 1) >= 0)
            return false;
        try { canonical = Create(value[..separator], value[(separator + 1)..]); return true; }
        catch (ArgumentException) { return false; }
    }

    /// <summary>
    /// Composes a canonical identifier from a namespace and a path; the namespace is normalized
    /// and both parts are lowercased and validated.
    /// </summary>
    /// <exception cref="ArgumentException">A part is empty, contains traversal segments, or illegal characters.</exception>
    public static string Create(string resourceNamespace, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceNamespace);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string ns = NormalizeNamespace(resourceNamespace.ToLowerInvariant());
        string normalizedPath = path.ToLowerInvariant();
        if (!IsPart(ns, false) || !IsPart(normalizedPath, true))
            throw new ArgumentException($"Invalid resource identifier '{resourceNamespace}:{path}'.");
        return $"{ns}:{normalizedPath}";
    }

    /// <summary>
    /// Tries to extract the (normalized) namespace of a namespaced identifier.
    /// </summary>
    /// <param name="value">The raw or canonical identifier.</param>
    /// <param name="resourceNamespace">The canonical namespace; empty when parsing failed.</param>
    /// <returns>True when the value is a valid namespaced identifier.</returns>
    public static bool TryGetNamespace(string? value, out string resourceNamespace)
    {
        if (TryParse(value, out string canonical))
        {
            resourceNamespace = canonical[..canonical.IndexOf(':')];
            return true;
        }
        resourceNamespace = string.Empty;
        return false;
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

    // ════════════════════════════════════════════════════════════
    // RUNTIME ID MAPPING
    // ════════════════════════════════════════════════════════════

    private readonly Dictionary<string, ushort> _idsByKey;
    private readonly Dictionary<ushort, string> _keysById;
    private ushort _nextId;

    /// <summary>Initializes an empty swapper; the first registered identity receives runtime ID 0.</summary>
    public IDSwapper()
    {
        _idsByKey = new Dictionary<string, ushort>(StringComparer.Ordinal);
        _keysById = new Dictionary<ushort, string>();
    }

    /// <summary>The number of identities registered so far.</summary>
    public int Count => _idsByKey.Count;

    /// <summary>
    /// Registers an identity and returns its runtime ID. The key is canonicalized (validated and
    /// namespace-normalized) before assignment; registration order is deterministic: IDs are
    /// handed out sequentially from 0.
    /// </summary>
    /// <exception cref="ArgumentException">The key is null, empty, or already registered (in canonical form).</exception>
    /// <exception cref="FormatException">The key is not a valid namespaced identifier.</exception>
    /// <exception cref="InvalidOperationException">The runtime ID space is exhausted.</exception>
    public ushort Register(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        string canonical = Parse(key);
        if (_idsByKey.ContainsKey(canonical))
            throw new ArgumentException($"Key '{canonical}' is already registered.", nameof(key));
        if (_nextId > ushort.MaxValue)
            throw new InvalidOperationException("The runtime ID space is exhausted.");
        ushort id = _nextId;
        _idsByKey[canonical] = id;
        _keysById[id] = canonical;
        _nextId++;
        return id;
    }

    /// <summary>Resolves a runtime ID back to its canonical identity.</summary>
    /// <exception cref="KeyNotFoundException">The runtime ID was never registered.</exception>
    public string Resolve(ushort id)
    {
        if (TryResolve(id, out string key))
            return key;
        throw new KeyNotFoundException($"Runtime ID {id} is not registered.");
    }

    /// <summary>Tries to resolve a runtime ID back to its canonical identity without throwing for unknown IDs.</summary>
    public bool TryResolve(ushort id, [MaybeNullWhen(false)] out string key) => _keysById.TryGetValue(id, out key);
}