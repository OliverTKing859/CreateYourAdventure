using CyA.Source.Module.Atlas.Packer.Packing;
using CyA.Source.Module.Atlas.Registry.Registration.Block;
using CyA.Source.Module.Block.Definition;
using CyA.Source.Module.Block.Identification.Runtime;
using CyA.Source.Module.Block.Registry;
using CyA.Source.Module.Block.RenderType;
using CyA.Source.Module.Configuration.Settings;
using CyA.Source.Module.Material;
using CyA.Source.Module.Material.Definition;
using CyA.Source.Module.Material.Registry;
using CyA.Source.Module.Model.Definition;
using CyA.Source.Module.Model.Registry;
using CyA.Source.Module.Texture;
using CyA.Source.Module.World.Chunk.Mesh;
using TKingEngine.API.Core.Game;
using TKingEngine.API.Infrastructure.Logger.Category;
using TKingEngine.API.Module.Assets;
using TKingEngine.API.Module.Material;
using TKingEngine.API.Module.Shader;
using TKingEngine.API.Module.Texture;

namespace CyA.Source.Module.World.Chunk.Visual;

/// <summary>
/// Prepares chunk visuals: resolves block models into per-face material and UV visuals,
/// integrates atlas regions, and obtains render materials through the Material domain.
/// </summary>
/// <remarks>
/// The builder owns chunk visual construction; texture resolution goes through the Texture
/// domain, atlas region data through the Atlas module, and material creation/mapping through
/// the Material domain.
/// </remarks>
internal sealed class ChunkVisualBuilder
{
    private readonly BlockRegistry _blocks;
    private readonly ModelRegistry _models;
    private readonly MaterialRegistry _materials;
    private readonly TextureAssets _textureAssets;
    private readonly BlockAtlas _atlas;
    private readonly MaterialAssets _materialAssets;

    public ChunkVisualBuilder(
        BlockRegistry blocks,
        ModelRegistry models,
        MaterialRegistry materials,
        TextureAssets textureAssets,
        BlockAtlas atlas,
        MaterialAssets materialAssets)
    {
        _blocks = blocks;
        _models = models;
        _materials = materials;
        _textureAssets = textureAssets;
        _atlas = atlas;
        _materialAssets = materialAssets;
    }

    /// <summary>
    /// Builds the per-block visual table consumed by <see cref="ChunkModelMeshBuilder"/>.
    /// </summary>
    /// <returns>The visual table and the number of material sections it references.</returns>
    public (ChunkBlockVisual[] Visuals, int MaterialCount) Build(IGameContext game, IShaderProgram shader, CyAGraphicsSettings graphics)
    {
        var visuals = new ChunkBlockVisual[_blocks.Count];
        for (int id = 0; id < visuals.Length; id++)
        {
            if (!_blocks.TryGet(new BlockRuntimeId(checked((ushort)id)), out BlockDefinition block))
                throw new InvalidOperationException($"Block runtime ID {id} is not registered.");
            var faces = new ChunkFaceVisual[Enum.GetValues<ModelFace>().Length];
            string? modelId = block.Model;
            if (modelId is not null)
            {
                if (!_models.TryGetResolved(modelId, out var model))
                    throw new InvalidOperationException($"Model '{modelId}' is not resolved.");
                foreach (var (direction, face) in model.Faces)
                {
                    string materialId = block.Materials[face.MaterialSlot];
                    if (!_materials.TryGet(materialId, out MaterialDefinition definition))
                        throw new InvalidOperationException($"Material '{materialId}' is not registered.");
                    string textureId = definition.Textures["albedo"];
                    AtlasRegion? atlasRegion = _atlas.TryGetRegion(textureId, out AtlasRegion? foundRegion)
                        ? foundRegion : null;
                    int atlasPage = atlasRegion?.Page ?? -1;
                    int materialIndex = _materialAssets.GetOrCreateMaterial(materialId, atlasPage, shader,
                        () => CreateMaterialSampler(game, graphics, textureId, atlasPage, atlasRegion));
                    ModelFaceDefinition meshFace = face;
                    if (atlasRegion is not null)
                    {
                        AtlasRegion region = atlasRegion;
                        (float u0, float v0) = region.Uv.Transform(face.U0, face.V0);
                        (float u1, float v1) = region.Uv.Transform(face.U1, face.V1);
                        meshFace = new ModelFaceDefinition(face.MaterialSlot, u0, v0, u1, v1);
                    }
                    faces[(int)direction] = new ChunkFaceVisual(materialIndex, meshFace);
                }
            }
            visuals[id] = new ChunkBlockVisual(block.RenderType == BlockRenderType.Custom, block.Occlusion == "full", faces);
        }
        return (visuals, _materialAssets.ManagedMaterials.Count);
    }

    private (ITexture Texture, TextureSamplerSettings Sampler) CreateMaterialSampler(
        IGameContext game,
        CyAGraphicsSettings graphics,
        string textureId,
        int atlasPage,
        AtlasRegion? atlasRegion)
    {
        ITexture materialTexture;
        if (atlasPage >= 0)
            materialTexture = _atlas.Pages[atlasPage];
        else
        {
            TextureResolution texture = _textureAssets.TryGetDefinition(textureId, out var textureDefinition)
                ? _textureAssets.Resolve(textureDefinition.AssetPath)
                : new TextureResolution(_textureAssets.GetFallbackTexture(), textureId, true, "Texture resource is not registered.");
            if (texture.IsFallback)
                game.Logger.Warn(LogCategory.Game, nameof(ChunkVisualBuilder), $"Texture '{textureId}' missing: {texture.Diagnostic}");
            materialTexture = texture.Texture;
        }
        TextureSamplerSettings samplerSettings = graphics.ToSamplerSettings();
        if (atlasRegion is not null)
            samplerSettings = atlasRegion.RestrictSampler(samplerSettings);
        return (materialTexture, samplerSettings);
    }
}