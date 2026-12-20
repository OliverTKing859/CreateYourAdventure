using System.Diagnostics.CodeAnalysis;

namespace CyA.Source.Module.Resource;

/// <summary>
/// A generic bidirectional mapper between string keys and dense <see cref="ushort"/> runtime IDs.
/// </summary>
/// <remarks>
/// <para>
/// IDs are assigned in deterministic registration order: the first registered key receives 0,
/// the next receives 1, and so on. Consumers such as the content registry reserve key 0 for
/// air by registering the air key first during finalization.
/// </para>
/// <para>This type is not block-specific; any resource identity can be swapped to a runtime ID.</para>
/// </remarks>
public sealed class IDSwapper
{
    private readonly Dictionary<string, ushort> _idsByKey;
    private readonly Dictionary<ushort, string> _keysById;
    private ushort _nextId;

    /// <summary>Initializes an empty swapper; the first registered key receives runtime ID 0.</summary>
    public IDSwapper()
    {
        _idsByKey = new Dictionary<string, ushort>(StringComparer.Ordinal);
        _keysById = new Dictionary<ushort, string>();
    }

    /// <summary>The number of keys registered so far.</summary>
    public int Count => _idsByKey.Count;

    /// <summary>
    /// Registers a key and returns its runtime ID. Registration order is deterministic:
    /// IDs are handed out sequentially from 0.
    /// </summary>
    /// <exception cref="ArgumentException">The key is null, empty, or already registered.</exception>
    /// <exception cref="InvalidOperationException">The runtime ID space is exhausted.</exception>
    public ushort Register(string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        if (_idsByKey.ContainsKey(key))
            throw new ArgumentException($"Key '{key}' is already registered.", nameof(key));
        if (_nextId > ushort.MaxValue)
            throw new InvalidOperationException("The runtime ID space is exhausted.");
        ushort id = _nextId;
        _idsByKey[key] = id;
        _keysById[id] = key;
        _nextId++;
        return id;
    }

    /// <summary>Resolves a runtime ID back to its key.</summary>
    /// <exception cref="KeyNotFoundException">The runtime ID was never registered.</exception>
    public string Resolve(ushort id)
    {
        if (TryResolve(id, out string key))
            return key;
        throw new KeyNotFoundException($"Runtime ID {id} is not registered.");
    }

    /// <summary>Tries to resolve a runtime ID back to its key without throwing for unknown IDs.</summary>
    public bool TryResolve(ushort id, [MaybeNullWhen(false)] out string key) => _keysById.TryGetValue(id, out key);
}