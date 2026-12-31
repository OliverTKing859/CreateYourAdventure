using CyA.Source.Core;
using CyA.Source.Module.Model.Definition;
using CyA.Source.Module.Model.Registry;

namespace CyA.Source.Module.Model;

/// <summary>
/// Resolves model inheritance before any render data is built.
/// </summary>
/// <remarks>
/// A model inherits geometry and faces from its parent chain; its own declarations override
/// the inherited values. Inheritance cycles and incomplete models are rejected with a diagnostic.
/// </remarks>
internal sealed class ModelResolver
{
    private readonly ModelRegistry _models;
    private readonly Dictionary<string, ResolvedModel> _resolved = [];
    private readonly HashSet<string> _visiting = [];

    /// <summary>Creates a resolver over a model registry.</summary>
    public ModelResolver(ModelRegistry models) => _models = models;

    /// <summary>
    /// Tries to resolve a model, including inherited geometry and faces.
    /// </summary>
    /// <returns>False with a diagnostic when the model is missing, part of a cycle, or incomplete.</returns>
    public bool TryResolve(string id, out ResolvedModel model, out RegistryDiagnostic? diagnostic)
    {
        if (_resolved.TryGetValue(id, out model!)) { diagnostic = null; return true; }
        if (!_models.TryGet(id, out ModelDefinition definition))
        {
            diagnostic = new("model.missing", $"Model '{id}' is not registered.");
            model = null!;
            return false;
        }
        if (!_visiting.Add(id))
        {
            diagnostic = new("model.cycle", $"Model inheritance cycle reaches '{id}'.");
            model = null!;
            return false;
        }
        try
        {
            string? geometry = definition.Geometry;
            var faces = new Dictionary<ModelFace, ModelFaceDefinition>();
            if (definition.Parent is { } parentId)
            {
                if (!TryResolve(parentId, out var parent, out diagnostic))
                {
                    diagnostic = new(diagnostic!.Code, $"Model '{id}': {diagnostic.Message}");
                    model = null!;
                    return false;
                }
                geometry ??= parent.Geometry;
                foreach (var face in parent.Faces) faces.Add(face.Key, face.Value);
            }
            foreach (var face in definition.Faces) faces[face.Key] = face.Value;
            if (geometry != "cube" || Enum.GetValues<ModelFace>().Any(face => !faces.ContainsKey(face)))
            {
                diagnostic = new("model.invalid", $"Model '{id}' must resolve cube geometry and all six faces.");
                model = null!;
                return false;
            }
            model = new ResolvedModel(id, geometry, faces);
            _resolved.Add(id, model);
            diagnostic = null;
            return true;
        }
        finally { _visiting.Remove(id); }
    }
}