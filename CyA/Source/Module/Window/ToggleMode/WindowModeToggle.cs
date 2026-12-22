using CyA.Source.Module.Input.Handle;
using TKingEngine.API.Core.Game;
using TKingEngine.API.Infrastructure.Logger.Category;
using TKingEngine.API.Module.Window;

namespace CyA.Source.Module.Window.ToggleMode;

/// <summary>
/// Owns the window mode toggle: cycles the window mode on the toggle action, applies it
/// through the engine runtime settings, requests the pending transition, and logs
/// application failures.
/// </summary>
/// <remarks>
/// The pending window transition is threaded through the caller (CyAGame) because camera
/// movement consumes it to gate input until the transition completes; this method returns
/// the (possibly updated) pending transition.
/// </remarks>
internal sealed class WindowModeToggle
{
    /// <summary>
    /// Applies the window mode toggle action for this frame and returns the window
    /// transition that is still pending.
    /// </summary>
    public WindowMode? Update(IGameContext game, WindowMode? pendingWindowMode)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (game.Input.IsActionPressed(GameplayHandles.ToggleWindowMode))
        {
            WindowMode nextMode = game.Window.Mode switch
            {
                WindowMode.Windowed => WindowMode.BorderlessWindowed,
                WindowMode.BorderlessWindowed => WindowMode.Fullscreen,
                WindowMode.Fullscreen => WindowMode.BorderlessFullscreen,
                _ => WindowMode.Windowed
            };

            RuntimeSettingsChangeResult result = game.Settings.UpdateWindow(
                new WindowSettingsChange { Mode = nextMode });
            if (result.Status is RuntimeSettingsChangeStatus.Applied
                or RuntimeSettingsChangeStatus.Pending)
            {
                pendingWindowMode = nextMode;
                game.Input.MouseDeltaControl();
            }
            if (result.Status is not RuntimeSettingsChangeStatus.Applied
                and not RuntimeSettingsChangeStatus.Pending
                and not RuntimeSettingsChangeStatus.NoChange)
            {
                game.Logger.Error(
                    LogCategory.Game,
                    nameof(WindowModeToggle),
                    $"Could not apply window mode '{nextMode}'. "
                    + $"Status: {result.Status}. "
                    + $"Reason: {result.Message ?? "No reason was provided."}");
            }
        }
        return pendingWindowMode;
    }
}