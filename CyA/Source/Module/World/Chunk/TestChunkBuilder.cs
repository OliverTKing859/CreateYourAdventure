using CyA.Source.Module.Block.Registry;
using CyA.Source.Module.World.Chunk.Coord;

namespace CyA.Source.Module.World.Chunk;

/// <summary>Prepares the layered test chunk used by the current single-chunk world.</summary>
internal static class TestChunkBuilder
{
    /// <summary>Builds the test chunk: grass on top, three dirt layers, then stone.</summary>
    public static Chunk Build(BlockRegistry blocks)
    {
        Chunk chunk = new(new ChunkCoord(0, 0, 0));
        ushort grass = blocks.RequireRuntimeId("createyouradventure:grass_block");
        ushort dirt = blocks.RequireRuntimeId("createyouradventure:dirt");
        ushort stone = blocks.RequireRuntimeId("createyouradventure:stone");
        for (int cx = 0; cx < Chunk.Size; cx++)
        for (int cy = 0; cy < Chunk.Size; cy++)
        for (int cz = 0; cz < Chunk.Size; cz++)
            chunk.SetBlock(cx, cy, cz, cy == 15 ? grass : cy >= 12 ? dirt : stone);
        return chunk;
    }
}