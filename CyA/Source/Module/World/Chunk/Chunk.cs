using CyA.Source.Module.World.Chunk.Coord;

namespace CyA.Source.Module.World.Chunk
{
    /// <summary>
    /// Represents a three-dimensional, fixed-size chunk of blocks within a voxel-based world.
    /// Chunks are the fundamental building blocks of infinite voxel worlds, partitioning the world
    /// into manageable 16x16x16 cubic sections for efficient storage, rendering, and processing.
    /// Each block is identified by a ushort ID (0–65535) for future mod compatibility.
    /// </summary>
    public class Chunk
    {
        /// <summary>The fixed size of a chunk in blocks along each axis (16x16x16 = 4096 blocks per chunk).</summary>
        public const int Size = 16;

        /// <summary>Gets the chunk coordinate that identifies this chunk's position in the world grid.</summary>
        public readonly ChunkCoord Coord;

        public bool IsDirty         { get; private set; } = true;
        public bool NeedsToMesh     { get; private set; } = true;
        public bool NeedsNeighborUpdate { get; private set; } = false;

        public void MarkDirty()   => IsDirty = true;
        public void MarkClean()   => IsDirty = false;

        public void MarkNeedsToMesh() => NeedsToMesh = true;
        public void MarkMeshed()      => NeedsToMesh = false;

        public void MarkNeedsNeighborUpdated() => NeedsNeighborUpdate = true;
        public void MarkNeighborUpdated()      => NeedsNeighborUpdate = false;

        private readonly ushort[,,] _blocks = new ushort[Size, Size, Size];

        /// <summary>Initializes a new chunk at the specified world grid position. All blocks are air (ID = 0) by default.</summary>
        public Chunk(ChunkCoord coord) => Coord = coord;

        /// <summary>Gets the block ID at the specified local chunk coordinates (0–15 per axis).</summary>
        public ushort GetBlock(int x, int y, int z) => _blocks[x, y, z];

        /// <summary>Sets the block ID at the specified local chunk coordinates. Flags the chunk as dirty if the block changes.</summary>
        public void SetBlock(int x, int y, int z, ushort id)
        {
            if (_blocks[x, y, z] == id) return;

            _blocks[x, y, z] = id;
            MarkDirty();
            MarkNeedsToMesh();

            if (x == 0 || x == Size - 1 ||
                y == 0 || y == Size - 1 ||
                z == 0 || z == Size - 1)
            {
                MarkNeedsNeighborUpdated();
            }
        }

        /// <summary>Returns true if the block at the given coordinates is air (ID = 0).</summary>
        public bool IsAir(int x, int y, int z) => _blocks[x, y, z] == 0;

        /// <summary>Returns true if the given coordinates are within valid chunk bounds [0, Size-1].</summary>
        public bool IsInBounds(int x, int y, int z) =>
            x >= 0 && x < Size &&
            y >= 0 && y < Size &&
            z >= 0 && z < Size;
    }
}
