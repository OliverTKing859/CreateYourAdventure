using CyA.Source.Module.World.Chunk.Config;

namespace CyA.Source.Module.Configuration
{
    internal sealed class CyAConfig
    {
        public CyAConfig(ChunkConfig world)
        {
            World = world;
        }

        public ChunkConfig World { get; }

        public static CyAConfig Defaults
            => new(new ChunkConfig(16));

        public static CyAConfig From(TKingEngine.API.Core.Game.IGameConfiguration configuration)
        {
            int chunkDistance = configuration.TryGet(
                "world",
                "chunk_distance",
                out int configuredChunkDistance)
                ? configuredChunkDistance
                : 16;
            return new CyAConfig(new ChunkConfig(chunkDistance));
        }
    }
}
