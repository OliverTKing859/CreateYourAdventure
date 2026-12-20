using System.Collections.Frozen;
using CyA.Source.Module.Block;

namespace CyA.Source.Module.Resource;

/// <summary>
/// Immutable gameplay and visual references for one block type.
/// </summary>
/// <remarks>
/// <para>
/// CyA maps the JSON render and collision vocabulary onto its own enums:
/// <c>"none"</c> becomes <see cref="BlockRenderType.Invisible"/> / <see cref="CollisionShape.None"/>
/// and <c>"model"</c> becomes <see cref="BlockRenderType.Custom"/> (the model-driven render path).
/// </para>
/// <para>
/// Occlusion remains a plain string because CyA has no occlusion enum yet; the content registry
/// accepts <c>"full"</c> and <c>"none"</c> only.
/// </para>
/// </remarks>
public sealed class BlockDefinition
{
    /// <summary>The canonical block identifier.</summary>
    public ResourceId Id { get; }

    /// <summary>Whether entities collide with this block's full volume.</summary>
    public bool Solid { get; }

    /// <summary>Whether this block hides the faces of its neighbours.</summary>
    public bool Opaque { get; }

    /// <summary>Whether this block may be replaced by other blocks (air and plants are replaceable).</summary>
    public bool Replaceable { get; }

    /// <summary>How this block is rendered; the content registry maps the JSON vocabulary onto this enum.</summary>
    public BlockRenderType RenderType { get; }

    /// <summary>The collision shape of this block.</summary>
    public CollisionShape Collision { get; }

    /// <summary>The occlusion behaviour, <c>"full"</c> or <c>"none"</c>.</summary>
    public string Occlusion { get; }

    /// <summary>The model this block renders, if any.</summary>
    public ResourceId? Model { get; }

    /// <summary>Material slot names mapped to material resource identifiers.</summary>
    public IReadOnlyDictionary<string, ResourceId> Materials { get; }

    /// <summary>
    /// Creates a validated block definition.
    /// </summary>
    /// <exception cref="ArgumentException">The ID, model ID, material slots, or material IDs are invalid.</exception>
    public BlockDefinition(ResourceId id, bool solid, bool opaque, bool replaceable,
        BlockRenderType renderType, CollisionShape collision, string occlusion, ResourceId? model,
        IReadOnlyDictionary<string, ResourceId>? materials = null)
    {
        if (!id.IsValid) throw new ArgumentException("Block ID must be valid.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(occlusion);
        if (model is { IsValid: false }) throw new ArgumentException("Model ID must be valid.", nameof(model));
        if (materials is not null && materials.Any(p => string.IsNullOrWhiteSpace(p.Key) || !p.Value.IsValid))
            throw new ArgumentException("Material slots and IDs must be valid.", nameof(materials));
        Id = id;
        Solid = solid;
        Opaque = opaque;
        Replaceable = replaceable;
        RenderType = renderType;
        Collision = collision;
        Occlusion = occlusion;
        Model = model;
        Materials = (materials ?? new Dictionary<string, ResourceId>()).ToFrozenDictionary(StringComparer.Ordinal);
    }
}