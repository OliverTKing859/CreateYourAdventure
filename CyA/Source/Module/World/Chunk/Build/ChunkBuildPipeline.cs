using CyA.Source.Module.Atlas.Registry.Registration.Block;
using CyA.Source.Module.Block.Registry;
using CyA.Source.Module.Configuration.Settings;
using CyA.Source.Module.Material;
using CyA.Source.Module.Material.Registry;
using CyA.Source.Module.Model.Registry;
using CyA.Source.Module.Texture;
using CyA.Source.Module.World.Chunk;
using CyA.Source.Module.World.Chunk.Mesh;
using CyA.Source.Module.World.Chunk.Neighbor;
using CyA.Source.Module.World.Chunk.Visual;
using TKingEngine.API.Core.Game;
using TKingEngine.API.Module.Material;
using TKingEngine.API.Module.Mesh;
using TKingEngine.API.Module.Mesh.Element;
using TKingEngine.API.Module.Mesh.Element.Format;
using TKingEngine.API.Module.Shader;

namespace CyA.Source.Module.World.Chunk.Build;

/// <summary>
/// Builds the renderable chunk meshes of the current game world: chunk data, visual
/// preparation, CPU mesh generation, GPU mesh creation, and the renderable chunk state.
/// </summary>
/// <remarks>
/// <para>
/// The pipeline sequences the Chunk domain builders — chunk data via <see cref="TestChunkBuilder"/>,
/// visual preparation via <see cref="ChunkVisualBuilder"/>, CPU mesh generation via
/// <see cref="ChunkModelMeshBuilder"/> — and owns the CPU-to-GPU boundary: each CPU mesh
/// section becomes a GPU mesh here and is associated with its resolved material.
/// </para>
/// <para>
/// The current world content is the layered test chunk. The test data remains a fixture
/// (<see cref="TestChunkBuilder"/>) and does not define the permanent Chunk architecture;
/// six-sided visibility and chunk-boundary behavior are owned by <see cref="ChunkModelMeshBuilder"/>
/// and <see cref="ChunkNeighborContext"/>.
/// </para>
/// </remarks>
internal sealed class ChunkBuildPipeline
{
    private readonly BlockRegistry _blocks;
    private readonly MaterialAssets _materials;
    private readonly ChunkVisualBuilder _visuals;
    private readonly List<ChunkRenderable> _renderables = new();

    public ChunkBuildPipeline(
        BlockRegistry blocks,
        ModelRegistry models,
        MaterialRegistry materials,
        TextureAssets textureAssets,
        BlockAtlas atlas,
        MaterialAssets materialAssets)
    {
        _blocks = blocks;
        _materials = materialAssets;
        _visuals = new ChunkVisualBuilder(blocks, models, materials, textureAssets, atlas, materialAssets);
    }

    /// <summary>The GPU meshes with their associated materials, ready for render submission.</summary>
    public IReadOnlyList<ChunkRenderable> Renderables => _renderables;

    /// <summary>
    /// Builds the current world's chunk renderables: test chunk data, chunk visuals, CPU mesh
    /// sections, and the GPU meshes associated with their materials.
    /// </summary>
    public void Build(IGameContext game, IShaderProgram shader, CyAGraphicsSettings graphics)
    {
        Chunk chunk = TestChunkBuilder.Build(_blocks);
        var (visuals, materialCount) = _visuals.Build(game, shader, graphics);
        IReadOnlyList<ChunkMeshSection> sections = ChunkModelMeshBuilder.Build(
            chunk, new ChunkNeighborContext(null, null, null, null, null, null), visuals, materialCount);

        foreach (ChunkMeshSection section in sections)
        {
            IMesh mesh = game.Mesh.Create(
                $"TestChunk_{chunk.Coord.X}_{chunk.Coord.Y}_{chunk.Coord.Z}_{section.Material}",
                section.Vertices, section.Indices,
                new MeshVertexElement("POSITION", 3, MeshVertexElementFormat.Float32, 0, 0),
                new MeshVertexElement("NORMAL", 3, MeshVertexElementFormat.Float32, 12, 1),
                new MeshVertexElement("UV", 2, MeshVertexElementFormat.Float32, 24, 2));
            _renderables.Add(new ChunkRenderable(mesh, _materials.ManagedMaterials[section.Material]));
        }
    }
}

/// <summary>A GPU mesh together with the material it renders.</summary>
/// <param name="Mesh">The GPU mesh buffer.</param>
/// <param name="Material">The render material of the chunk section.</param>
internal readonly record struct ChunkRenderable(IMesh Mesh, IMaterial Material);