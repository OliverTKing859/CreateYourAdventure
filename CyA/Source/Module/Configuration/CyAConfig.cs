namespace CyA.Source.Module.Configuration
{
    internal sealed class CyAConfig
    {
        public CyAConfig(WorldConfig world)
        {
            World = world;
        }

        public WorldConfig World { get; }

        public static CyAConfig Defaults
            => new(new WorldConfig(16));

        public static CyAConfig From(TKingEngine.API.Core.Game.IGameConfiguration configuration)
        {
            int chunkDistance = configuration.TryGet(
                "world",
                "chunk_distance",
                out int configuredChunkDistance)
                ? configuredChunkDistance
                : 16;
            return new CyAConfig(new WorldConfig(chunkDistance));
        }
    }
}
