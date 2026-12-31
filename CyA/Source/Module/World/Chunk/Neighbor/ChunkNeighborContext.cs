namespace CyA.Source.Module.World.Chunk.Neighbor
{
    /// <summary>
    /// Pure data container holding references to the 6 direct neighbours of a chunk.
    /// Null means the neighbour is not loaded.
    /// All logic that uses this data lives in the systems that consume it (e.g. MeshBuilder).
    ///
    /// Axis convention:
    ///   PosX = +X (Right)   NegX = -X (Left)
    ///   PosY = +Y (Top)     NegY = -Y (Bottom)
    ///   PosZ = +Z (Front)   NegZ = -Z (Back)
    /// </summary>
    public readonly struct ChunkNeighborContext
    {
        public readonly Chunk? PosX;
        public readonly Chunk? NegX;
        public readonly Chunk? PosY;
        public readonly Chunk? NegY;
        public readonly Chunk? PosZ;
        public readonly Chunk? NegZ;

        public ChunkNeighborContext(
            Chunk? posX, Chunk? negX,
            Chunk? posY, Chunk? negY,
            Chunk? posZ, Chunk? negZ)
        {
            PosX = posX; NegX = negX;
            PosY = posY; NegY = negY;
            PosZ = posZ; NegZ = negZ;
        }

        /// <summary>
        /// Returns the block ID at the given local coordinate extended one step beyond a chunk boundary
        /// into the appropriate neighbour chunk. Only valid for coordinates exactly one step outside
        /// chunk bounds (x == -1 or x == Size, etc.).
        /// Returns 0 (air) if the neighbour is not loaded.
        /// </summary>
        public ushort GetBorderBlock(int x, int y, int z)
        {
            int size = Chunk.Size;

            if (x == size)
                return PosX is not null && PosX.IsInBounds(0, y, z)
                    ? PosX.GetBlock(0, y, z) : (ushort)0;

            if (x == -1)
                return NegX is not null && NegX.IsInBounds(size - 1, y, z)
                    ? NegX.GetBlock(size - 1, y, z) : (ushort)0;

            if (y == size)
                return PosY is not null && PosY.IsInBounds(x, 0, z)
                    ? PosY.GetBlock(x, 0, z) : (ushort)0;

            if (y == -1)
                return NegY is not null && NegY.IsInBounds(x, size - 1, z)
                    ? NegY.GetBlock(x, size - 1, z) : (ushort)0;

            if (z == size)
                return PosZ is not null && PosZ.IsInBounds(x, y, 0)
                    ? PosZ.GetBlock(x, y, 0) : (ushort)0;

            if (z == -1)
                return NegZ is not null && NegZ.IsInBounds(x, y, size - 1)
                    ? NegZ.GetBlock(x, y, size - 1) : (ushort)0;

            return 0;
        }

        /// <summary>Returns true if all 6 neighbours are loaded.</summary>
        public bool IsComplete =>
            PosX is not null && NegX is not null &&
            PosY is not null && NegY is not null &&
            PosZ is not null && NegZ is not null;

        /// <summary>Returns how many neighbours are currently loaded (0–6).</summary>
        public int LoadedCount =>
            (PosX is not null ? 1 : 0) + (NegX is not null ? 1 : 0) +
            (PosY is not null ? 1 : 0) + (NegY is not null ? 1 : 0) +
            (PosZ is not null ? 1 : 0) + (NegZ is not null ? 1 : 0);
    }
}
