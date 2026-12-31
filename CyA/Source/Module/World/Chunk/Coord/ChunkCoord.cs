namespace CyA.Source.Module.World.Chunk.Coord
{
    public readonly struct ChunkCoord : IEquatable<ChunkCoord>
    {
        public readonly long X;
        public readonly long Y;
        public readonly long Z;

        public ChunkCoord(long x, long y, long z) => (X, Y, Z) = (x, y, z);

        public long DistanceSquaredTo(ChunkCoord other)
        {
            long dx = X - other.X;
            long dy = Y - other.Y;
            long dz = Z - other.Z;
            return dx * dx + dy * dy + dz * dz;
        }

        public bool Equals(ChunkCoord other) => X == other.X && Y == other.Y && Z == other.Z;
        public override bool Equals(object? obj) => obj is ChunkCoord other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y, Z);
        public override string ToString() => $"({X}, {Y}, {Z})";
    }
}
