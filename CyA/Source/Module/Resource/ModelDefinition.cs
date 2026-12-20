using System.Collections.Frozen;

namespace CyA.Source.Module.Resource;

/// <summary>
/// The six directions of an axis-aligned block; up is positive Y.
/// </summary>
public enum ModelFace
{
    /// <summary>The face pointing upward (+Y).</summary>
    Up,
    /// <summary>The face pointing downward (-Y).</summary>
    Down,
    /// <summary>The face pointing north (-Z).</summary>
    North,
    /// <summary>The face pointing south (+Z).</summary>
    South,
    /// <summary>The face pointing east (+X).</summary>
    East,
    /// <summary>The face pointing west (-X).</summary>
    West
}

/// <summary>
/// A face's material slot and normalized UV rectangle.
/// </summary>
/// <param name="MaterialSlot">The material slot name this face samples.</param>
/// <param name="U0">The left UV coordinate.</param>
/// <param name="V0">The top UV coordinate.</param>
/// <param name="U1">The right UV coordinate.</param>
/// <param name="V1">The bottom UV coordinate.</param>
public sealed record ModelFaceDefinition(string MaterialSlot, float U0, float V0, float U1, float V1);

/// <summary>
/// A model draft; unspecified geometry and faces inherit from the parent.
/// </summary>
/// <remarks>
/// A model may declare a parent model identifier and override individual faces. The content
/// registry resolves inheritance before any render data is built.
/// </remarks>
public sealed class ModelDefinition
{
    /// <summary>The canonical model identifier.</summary>
    public ResourceId Id { get; }

    /// <summary>The optional parent model this draft inherits from.</summary>
    public ResourceId? Parent { get; }

    /// <summary>The optional geometry name, for example <c>cube</c>.</summary>
    public string? Geometry { get; }

    /// <summary>The faces this draft declares explicitly.</summary>
    public IReadOnlyDictionary<ModelFace, ModelFaceDefinition> Faces { get; }

    /// <summary>
    /// Creates a validated model draft.
    /// </summary>
    /// <exception cref="ArgumentException">The ID or parent ID is invalid, or a face lacks a material slot.</exception>
    public ModelDefinition(ResourceId id, ResourceId? parent, string? geometry,
        IReadOnlyDictionary<ModelFace, ModelFaceDefinition> faces)
    {
        if (!id.IsValid) throw new ArgumentException("Model ID must be valid.", nameof(id));
        if (parent is { IsValid: false }) throw new ArgumentException("Parent ID must be valid.", nameof(parent));
        ArgumentNullException.ThrowIfNull(faces);
        if (faces.Any(f => f.Value is null || string.IsNullOrWhiteSpace(f.Value.MaterialSlot)))
            throw new ArgumentException("Each face must have a material slot.", nameof(faces));
        Id = id;
        Parent = parent;
        Geometry = geometry;
        Faces = faces.ToFrozenDictionary();
    }
}

/// <summary>
/// Validated model data with inherited values already resolved.
/// </summary>
/// <remarks>
/// Produced by the content registry during finalization; every resolved model declares cube
/// geometry and all six faces.
/// </remarks>
public sealed class ResolvedModel
{
    /// <summary>The canonical model identifier.</summary>
    public ResourceId Id { get; }

    /// <summary>The resolved geometry name, for example <c>cube</c>.</summary>
    public string Geometry { get; }

    /// <summary>All six faces with inherited values applied.</summary>
    public IReadOnlyDictionary<ModelFace, ModelFaceDefinition> Faces { get; }

    /// <summary>Creates a resolved model.</summary>
    public ResolvedModel(ResourceId id, string geometry, IReadOnlyDictionary<ModelFace, ModelFaceDefinition> faces)
    {
        Id = id;
        Geometry = geometry;
        Faces = faces.ToFrozenDictionary();
    }
}