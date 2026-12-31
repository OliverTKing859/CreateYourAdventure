using System.Runtime.InteropServices;
using CyA.Source.Module.Model.Definition;
using CyA.Source.Module.World.Chunk.Build;
using CyA.Source.Module.World.Chunk.Neighbor;

namespace CyA.Source.Module.World.Chunk.Mesh;

/// <summary>Pre-resolved model data indexed by a chunk's runtime block IDs.</summary>
internal sealed record ChunkBlockVisual(bool Visible, bool Occludes, ChunkFaceVisual[] Faces);
internal readonly record struct ChunkFaceVisual(int Material, ModelFaceDefinition Face);
internal sealed record ChunkMeshSection(int Material, ReadOnlyMemory<byte> Vertices, ReadOnlyMemory<byte> Indices);

/// <summary>Emits visible cube faces into sections grouped by resolved material.</summary>
/// <remarks>
/// <para>
/// CPU-side mesh generation only: this builder produces the per-material vertex and index
/// buffers (<see cref="ChunkMeshSection"/>). GPU mesh creation is a separate step owned by
/// <see cref="ChunkBuildPipeline"/>.
/// </para>
/// <para>
/// Visibility and boundary rules: a face is emitted when its own block is visible and the
/// adjacent block in the direction does not occlude it. Adjacent blocks are resolved through
/// <see cref="GetNeighborBlock"/>: inside the chunk bounds from the chunk data, across a chunk
/// boundary from the neighbor context; an unloaded neighbor reads as air, so boundary faces
/// remain visible. The six <see cref="Directions"/> entries cover all six model faces; future
/// meshing strategies (for example greedy meshing) reuse this directional vocabulary and the
/// same visibility semantics.
/// </para>
/// </remarks>
internal static class ChunkModelMeshBuilder
{
    /// <summary>
    /// The six chunk-meshing directions: neighbor offset, model face, and the quad's vertex
    /// layout (corner positions and UVs). Vertex order, normals, and UV orientation match the
    /// existing chunk builder. This is the shared directional vocabulary for current and future
    /// meshing strategies.
    /// </summary>
    internal static readonly (int X, int Y, int Z, ModelFace Face, float[] Vertices)[] Directions =
    [
        (0, 0, 1, ModelFace.South, [0,0,1,0,1, 1,0,1,1,1, 1,1,1,1,0, 0,1,1,0,0]),
        (0, 0,-1, ModelFace.North, [0,0,0,1,1, 0,1,0,1,0, 1,1,0,0,0, 1,0,0,0,1]),
        (-1,0, 0, ModelFace.West,  [0,0,1,1,1, 0,1,1,1,0, 0,1,0,0,0, 0,0,0,0,1]),
        (1, 0, 0, ModelFace.East,  [1,0,0,1,1, 1,1,0,1,0, 1,1,1,0,0, 1,0,1,0,1]),
        (0, 1, 0, ModelFace.Up,    [0,1,0,0,0, 0,1,1,0,1, 1,1,1,1,1, 1,1,0,1,0]),
        (0,-1, 0, ModelFace.Down,  [0,0,1,0,1, 0,0,0,0,0, 1,0,0,1,0, 1,0,1,1,1])
    ];

    public static IReadOnlyList<ChunkMeshSection> Build(Chunk chunk, ChunkNeighborContext neighbors,
        IReadOnlyList<ChunkBlockVisual> blocks, int materialCount)
    {
        ArgumentNullException.ThrowIfNull(chunk);
        ArgumentNullException.ThrowIfNull(blocks);
        var sections = new Section?[materialCount];
        for (int x = 0; x < Chunk.Size; x++)
        for (int y = 0; y < Chunk.Size; y++)
        for (int z = 0; z < Chunk.Size; z++)
        {
            ChunkBlockVisual block = GetVisual(blocks, chunk.GetBlock(x, y, z));
            if (!block.Visible) continue;
            foreach (var direction in Directions)
            {
                int nx = x + direction.X, ny = y + direction.Y, nz = z + direction.Z;
                ushort neighbor = GetNeighborBlock(chunk, neighbors, nx, ny, nz);
                if (GetVisual(blocks, neighbor).Occludes) continue;
                ChunkFaceVisual face = block.Faces[(int)direction.Face];
                if ((uint)face.Material >= (uint)sections.Length) throw new InvalidOperationException("Invalid material section.");
                Section section = sections[face.Material] ??= new Section();
                uint vertexBase = checked((uint)(section.Vertices.Count / 8));
                for (int i = 0; i < 4; i++)
                {
                    int offset = i * 5;
                    float[] v = direction.Vertices;
                    section.Vertices.Add(x + v[offset]); section.Vertices.Add(y + v[offset + 1]); section.Vertices.Add(z + v[offset + 2]);
                    section.Vertices.Add(direction.X); section.Vertices.Add(direction.Y); section.Vertices.Add(direction.Z);
                    section.Vertices.Add(face.Face.U0 + v[offset + 3] * (face.Face.U1 - face.Face.U0));
                    section.Vertices.Add(face.Face.V0 + v[offset + 4] * (face.Face.V1 - face.Face.V0));
                }
                section.Indices.Add(vertexBase); section.Indices.Add(vertexBase + 1); section.Indices.Add(vertexBase + 2);
                section.Indices.Add(vertexBase + 2); section.Indices.Add(vertexBase + 3); section.Indices.Add(vertexBase);
            }
        }
        var result = new List<ChunkMeshSection>();
        for (int i = 0; i < sections.Length; i++)
        {
            if (sections[i] is not { } section) continue;
            result.Add(new ChunkMeshSection(i,
                MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(section.Vertices)).ToArray(),
                MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(section.Indices)).ToArray()));
        }
        return result;
    }

    /// <summary>
    /// Resolves the block ID adjacent to the given position: inside the chunk bounds from the
    /// chunk data; across a chunk boundary through the neighbor context. An unloaded neighbor
    /// reads as air, so boundary faces remain visible.
    /// </summary>
    internal static ushort GetNeighborBlock(Chunk chunk, ChunkNeighborContext neighbors, int x, int y, int z)
        => chunk.IsInBounds(x, y, z) ? chunk.GetBlock(x, y, z) : neighbors.GetBorderBlock(x, y, z);

    private static ChunkBlockVisual GetVisual(IReadOnlyList<ChunkBlockVisual> blocks, ushort id)
        => id < blocks.Count ? blocks[id] : throw new InvalidOperationException($"Invalid runtime block ID {id}.");

    private sealed class Section
    {
        public readonly List<float> Vertices = new();
        public readonly List<uint> Indices = new();
    }
}
