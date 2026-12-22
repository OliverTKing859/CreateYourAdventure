using System.Collections.Frozen;
using CyA.Source.Core;

namespace CyA.Source.Module.Material.Definition;

/// <summary>
/// A content-level material definition, independent of the mutable render-facing material.
/// </summary>
/// <remarks>
/// Textures are addressed by named slots, for example <c>albedo</c>; slot keys are compared
/// ordinally.
/// </remarks>
public sealed class MaterialDefinition
{
    /// <summary>The canonical material identifier.</summary>
    public string Id { get; }

    /// <summary>The render layer this material belongs to, for example <c>opaque</c>.</summary>
    public string RenderLayer { get; }

    /// <summary>Texture slot names mapped to texture identifiers.</summary>
    public IReadOnlyDictionary<string, string> Textures { get; }

    /// <summary>
    /// Creates a validated material definition.
    /// </summary>
    /// <exception cref="ArgumentException">The ID is invalid, the render layer is empty, or a texture slot/ID is invalid.</exception>
    public MaterialDefinition(string id, string renderLayer, IReadOnlyDictionary<string, string> textures)
    {
        if (!IDSwapper.TryParse(id, out _)) throw new ArgumentException("Material ID must be valid.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(renderLayer);
        ArgumentNullException.ThrowIfNull(textures);
        if (textures.Any(p => string.IsNullOrWhiteSpace(p.Key) || !IDSwapper.TryParse(p.Value, out _)))
            throw new ArgumentException("Material slots and IDs must be valid.", nameof(textures));
        Id = id;
        RenderLayer = renderLayer;
        Textures = textures.ToFrozenDictionary(StringComparer.Ordinal);
    }
}