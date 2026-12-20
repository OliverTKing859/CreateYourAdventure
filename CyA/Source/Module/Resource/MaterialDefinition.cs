using System.Collections.Frozen;

namespace CyA.Source.Module.Resource;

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
    public ResourceId Id { get; }

    /// <summary>The render layer this material belongs to, for example <c>opaque</c>.</summary>
    public string RenderLayer { get; }

    /// <summary>Texture slot names mapped to texture resource identifiers.</summary>
    public IReadOnlyDictionary<string, ResourceId> Textures { get; }

    /// <summary>
    /// Creates a validated material definition.
    /// </summary>
    /// <exception cref="ArgumentException">The ID is invalid, the render layer is empty, or a texture slot/ID is invalid.</exception>
    public MaterialDefinition(ResourceId id, string renderLayer, IReadOnlyDictionary<string, ResourceId> textures)
    {
        if (!id.IsValid) throw new ArgumentException("Material ID must be valid.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(renderLayer);
        ArgumentNullException.ThrowIfNull(textures);
        if (textures.Any(p => string.IsNullOrWhiteSpace(p.Key) || !p.Value.IsValid))
            throw new ArgumentException("Texture slots and IDs must be valid.", nameof(textures));
        Id = id;
        RenderLayer = renderLayer;
        Textures = textures.ToFrozenDictionary(StringComparer.Ordinal);
    }
}