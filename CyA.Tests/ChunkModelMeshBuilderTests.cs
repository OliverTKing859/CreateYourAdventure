using CyA.Source.Module.Model.Definition;
using CyA.Source.Module.World.Chunk;
using CyA.Source.Module.World.Chunk.Coord;
using CyA.Source.Module.World.Chunk.Mesh;
using CyA.Source.Module.World.Chunk.Neighbor;
using Xunit;

namespace CyA.Tests;

public class ChunkModelMeshBuilderTests
{
    private static readonly ChunkNeighborContext NoNeighbors = new(null, null, null, null, null, null);

    private static ChunkBlockVisual[] Visuals()
    {
        static ChunkFaceVisual Face(int material) => new(material, new ModelFaceDefinition("slot", 0, 0, 1, 1));
        static ChunkBlockVisual Cube(int material) => new(true, true, Enumerable.Repeat(Face(material), 6).ToArray());
        ChunkBlockVisual grass = Cube(2);
        grass.Faces[(int)ModelFace.Up] = Face(3);
        grass.Faces[(int)ModelFace.Down] = Face(1);
        return [new(false, false, new ChunkFaceVisual[6]), Cube(0), Cube(1), grass];
    }

    [Fact]
    public void AirIsEmptyAndSingleBlockHasSixFaces()
    {
        var chunk = new Chunk(new ChunkCoord(0, 0, 0));
        Assert.Empty(ChunkModelMeshBuilder.Build(chunk, NoNeighbors, Visuals(), 4));
        chunk.SetBlock(1, 1, 1, 1);
        var sections = ChunkModelMeshBuilder.Build(chunk, NoNeighbors, Visuals(), 4);
        Assert.Equal(6 * 6 * sizeof(uint), Assert.Single(sections).Indices.Length);
    }

    [Fact]
    public void IsolatedGrassUsesTopBottomAndSideMaterials()
    {
        var chunk = new Chunk(new ChunkCoord(0, 0, 0));
        chunk.SetBlock(1, 1, 1, 3);
        var faces = ChunkModelMeshBuilder.Build(chunk, NoNeighbors, Visuals(), 4)
            .ToDictionary(section => section.Material, section => section.Indices.Length / (6 * sizeof(uint)));
        Assert.Equal(1, faces[3]);
        Assert.Equal(1, faces[1]);
        Assert.Equal(4, faces[2]);
    }

    [Fact]
    public void LayeredChunkCullsInternalFacesAndUsesFaceMaterials()
    {
        var chunk = new Chunk(new ChunkCoord(0, 0, 0));
        for (int x = 0; x < Chunk.Size; x++)
        for (int y = 0; y < Chunk.Size; y++)
        for (int z = 0; z < Chunk.Size; z++)
            chunk.SetBlock(x, y, z, (ushort)(y == 15 ? 3 : y >= 12 ? 2 : 1));
        Assert.Equal((ushort)3, chunk.GetBlock(0, 15, 0));
        Assert.Equal((ushort)2, chunk.GetBlock(0, 12, 0));
        Assert.Equal((ushort)1, chunk.GetBlock(0, 11, 0));
        var faces = ChunkModelMeshBuilder.Build(chunk, NoNeighbors, Visuals(), 4)
            .ToDictionary(section => section.Material, section => section.Indices.Length / (6 * sizeof(uint)));
        Assert.Equal(1536, faces.Values.Sum());
        Assert.Equal(1024, faces[0]); // bottom plus twelve rows of stone sides
        Assert.Equal(192, faces[1]);
        Assert.Equal(64, faces[2]);
        Assert.Equal(256, faces[3]);
    }

    [Fact]
    public void LoadedNeighborOccludesBoundaryFaces()
    {
        var chunk = new Chunk(new ChunkCoord(0, 0, 0));
        var neighbor = new Chunk(new ChunkCoord(1, 0, 0));
        chunk.SetBlock(15, 1, 1, 1);
        neighbor.SetBlock(0, 1, 1, 1);
        var sections = ChunkModelMeshBuilder.Build(chunk, new ChunkNeighborContext(neighbor, null, null, null, null, null), Visuals(), 4);
        Assert.Equal(5 * 6 * sizeof(uint), Assert.Single(sections).Indices.Length);
    }

    [Fact]
    public void GetNeighborBlockResolvesAcrossChunkBoundaries()
    {
        var chunk = new Chunk(new ChunkCoord(0, 0, 0));
        chunk.SetBlock(1, 1, 1, 7);
        var neighbor = new Chunk(new ChunkCoord(1, 0, 0));
        neighbor.SetBlock(0, 1, 1, 9);
        var context = new ChunkNeighborContext(neighbor, null, null, null, null, null);

        Assert.Equal((ushort)7, ChunkModelMeshBuilder.GetNeighborBlock(chunk, context, 1, 1, 1));
        Assert.Equal((ushort)9, ChunkModelMeshBuilder.GetNeighborBlock(chunk, context, Chunk.Size, 1, 1));
        Assert.Equal((ushort)0, ChunkModelMeshBuilder.GetNeighborBlock(chunk, context, -1, 1, 1));
    }

    [Fact]
    public void DirectionsCoverAllSixModelFaces()
    {
        Assert.Equal(Enum.GetValues<ModelFace>().Length, ChunkModelMeshBuilder.Directions.Length);
        Assert.Equal(6, ChunkModelMeshBuilder.Directions.Select(direction => direction.Face).Distinct().Count());
    }
}
