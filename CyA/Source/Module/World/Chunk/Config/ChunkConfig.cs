namespace CyA.Source.Module.World.Chunk.Config
{
    internal sealed class ChunkConfig
    {
        public ChunkConfig(int chunkDistance)
        {
            ChunkDistance = chunkDistance;
        }

        public int ChunkDistance { get; }
    }
}
