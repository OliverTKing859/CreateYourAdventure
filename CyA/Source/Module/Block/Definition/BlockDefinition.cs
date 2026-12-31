using System.Collections.Frozen;
using CyA.Source.Core;
using CyA.Source.Module.Block.RenderType;
using CyA.Source.Module.Block.Shape;

namespace CyA.Source.Module.Block.Definition;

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
/// Occlusion remains a plain string because CyA has no occlusion enum yet; the block registry
/// accepts <c>"full"</c> and <c>"none"</c> only.
/// </para>
/// </remarks>
public sealed class BlockDefinition
{
    /// <summary>The canonical block identifier.</summary>
    public string Id { get; }

    /// <summary>Whether entities collide with this block's full volume.</summary>
    public bool Solid { get; }

    /// <summary>Whether this block hides the faces of its neighbours.</summary>
    public bool Opaque { get; }

    /// <summary>Whether this block may be replaced by other blocks (air and plants are replaceable).</summary>
    public bool Replaceable { get; }

    /// <summary>How this block is rendered; the block registry maps the JSON vocabulary onto this enum.</summary>
    public BlockRenderType RenderType { get; }

    /// <summary>The collision shape of this block.</summary>
    public CollisionShape Collision { get; }

    /// <summary>The occlusion behaviour, <c>"full"</c> or <c>"none"</c>.</summary>
    public string Occlusion { get; }

    /// <summary>The model this block renders, if any.</summary>
    public string? Model { get; }

    /// <summary>Material slot names mapped to material identifiers.</summary>
    public IReadOnlyDictionary<string, string> Materials { get; }

    /// <summary>
    /// Creates a validated block definition.
    /// </summary>
    /// <exception cref="ArgumentException">The ID, model ID, material slots, or material IDs are invalid.</exception>
    public BlockDefinition(string id, bool solid, bool opaque, bool replaceable,
        BlockRenderType renderType, CollisionShape collision, string occlusion, string? model,
        IReadOnlyDictionary<string, string>? materials = null)
    {
        if (!IDSwapper.TryParse(id, out _)) throw new ArgumentException("Block ID must be valid.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(occlusion);
        if (model is not null && !IDSwapper.TryParse(model, out _)) throw new ArgumentException("Model ID must be valid.", nameof(model));
        if (materials is not null && materials.Any(p => string.IsNullOrWhiteSpace(p.Key) || !IDSwapper.TryParse(p.Value, out _)))
            throw new ArgumentException("Material slots and IDs must be valid.", nameof(materials));
        Id = id;
        Solid = solid;
        Opaque = opaque;
        Replaceable = replaceable;
        RenderType = renderType;
        Collision = collision;
        Occlusion = occlusion;
        Model = model;
        Materials = (materials ?? new Dictionary<string, string>()).ToFrozenDictionary(StringComparer.Ordinal);
    }
}