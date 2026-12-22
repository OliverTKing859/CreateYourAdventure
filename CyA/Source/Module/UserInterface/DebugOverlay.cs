using TKingEngine.API.Core.Game;
using TKingEngine.Mathematics.Albredo;
using TKingEngine.Mathematics.Albredo.Vector3;

namespace CyA.Source.Module.UI;

/// <summary>
/// Owns the debug overlay: block, chunk, and local coordinate calculation from the camera
/// position and their presentation in the game panel.
/// </summary>
internal sealed class DebugOverlay
{
    /// <summary>Refreshes the debug overlay from the current camera position.</summary>
    public void Update(IGameContext game)
    {
        Vec3F<float> camPos = game.Camera.Position;
        int chunkSize = World.Chunk.Chunk.Size;
        long blockX = (long)MathF.Floor(camPos.X);
        long blockY = (long)MathF.Floor(camPos.Y);
        long blockZ = (long)MathF.Floor(camPos.Z);
        long chunkX = (long)Math.Floor((double)camPos.X / chunkSize);
        long chunkY = (long)Math.Floor((double)camPos.Y / chunkSize);
        long chunkZ = (long)Math.Floor((double)camPos.Z / chunkSize);
        int  localX = (int)(blockX - chunkX * chunkSize);
        int  localY = (int)(blockY - chunkY * chunkSize);
        int  localZ = (int)(blockZ - chunkZ * chunkSize);

        game.UI.SetGamePanel(new (string Label, string Value)[]
        {
            ("Block",  $"{blockX}, {blockY}, {blockZ}"),
            ("Chunk",  $"{chunkX}, {chunkY}, {chunkZ}"),
            ("Local",  $"{localX}, {localY}, {localZ}"),
        });
    }
}