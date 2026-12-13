namespace CyA.Source.Module.Configuration
{
    internal sealed class WorldConfig
    {
        public WorldConfig(int chunkDistance)
        {
            ChunkDistance = chunkDistance;
        }

        public int ChunkDistance { get; }
    }
}
