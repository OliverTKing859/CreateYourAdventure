using CyA.Source.Module.Input.Handle;
using TKingEngine.API.Core.Game;
using TKingEngine.API.Infrastructure.Logger.Category;
using TKingEngine.API.Module.Cursor.Modes;

namespace CyA.Source;

/// <summary>
/// Handles the debug input actions of the game update loop and logs their messages.
/// </summary>
/// <remarks>
/// <para>
/// This type owns the debug input behavior: the inventory cursor toggle with its log
/// messages, the double-jump, long-jump, and debug-key messages, and the F8/F9/F10
/// graphics debug toggles. CyAGame invokes one method per group.
/// </para>
/// <para>
/// The log source label is <c>TestInputLogger</c>; message texts are unchanged from the
/// former CyAGame log calls.
/// </para>
/// </remarks>
internal static class TestInputLogger
{
    /// <summary>
    /// Handles the inventory cursor toggle and logs the inventory, double-jump, long-jump,
    /// and debug-key input messages.
    /// </summary>
    public static void HandleDebugInput(IGameContext game)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (game.Input.IsActionPressed(GameplayHandles.Inventar))
        {
            LogInventar(game);

            if (game.Cursor.GetCursorMode() == CursorMode.Locked)
            {
                game.Cursor.SetCursorMode(CursorMode.Visible);
                LogCursorNormal(game);
            }
            else
            {
                game.Cursor.SetCursorMode(CursorMode.Locked);
                LogCursorLocked(game);
            }
        }

        if (game.Input.IsActionDoublePressed(GameplayHandles.MoveUpDouble))
            LogDoubleJump(game);

        if (game.Input.IsActionLongPressed(GameplayHandles.MoveUpLong))
            LogLongJump(game);

        if (game.Input.IsActionHeld(GameplayHandles.Debug))
            LogDebugF3(game);
    }

    /// <summary>
    /// Handles the F8/F9/F10 graphics debug toggles: textures, triangle-edge overlay, and
    /// index markers.
    /// </summary>
    public static void HandleDebugToggles(IGameContext game)
    {
        ArgumentNullException.ThrowIfNull(game);
        // F8 = textures, F9 = triangle-edge overlay, F10 = index markers.
        if (game.Input.IsActionPressed(GameplayHandles.DebugVertices))
            game.Graphics.ToggleVertices();

        if (game.Input.IsActionPressed(GameplayHandles.DebugIndices))
            game.Graphics.ToggleIndices();

        if (game.Input.IsActionPressed(GameplayHandles.DebugTextures))
            game.Graphics.ToggleTextures();
    }

    private static void LogInventar(IGameContext game) => Info(game, "Inventar");

    private static void LogCursorNormal(IGameContext game) => Info(game, "Cursor NORMAL");

    private static void LogCursorLocked(IGameContext game) => Info(game, "Cursor LOCKED");

    private static void LogDoubleJump(IGameContext game) => Info(game, "DOUBLE JUMP");

    private static void LogLongJump(IGameContext game) => Info(game, "LONG JUMP");

    private static void LogDebugF3(IGameContext game) => Info(game, "F3");

    private static void Info(IGameContext game, string message)
    {
        ArgumentNullException.ThrowIfNull(game);
        game.Logger.Info(LogCategory.Game, nameof(TestInputLogger), message);
    }
}