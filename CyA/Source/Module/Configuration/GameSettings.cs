using CyA.Source.Module.Configuration.Settings;
using TKingEngine.API.Core.Game;

namespace CyA.Source.Module.Configuration;

/// <summary>
/// Runtime holder of the CyA settings document. The Configuration module coordinates the
/// settings of the individual CyA modules; this store is the single mutable source of the
/// current camera and graphics settings.
/// </summary>
/// <remarks>
/// Modules read <see cref="Current"/>; the graphics settings transaction replaces the graphics
/// portion via <see cref="ReplaceGraphics"/> and rolls back via <see cref="Restore"/>.
/// </remarks>
internal sealed class GameSettings
{
    private CyASettings _current = CyASettings.Defaults;

    /// <summary>The current settings document.</summary>
    public CyASettings Current => _current;

    /// <summary>Applies an engine-provided settings document.</summary>
    public void Apply(IGameConfiguration settings) => _current = CyASettings.From(settings);

    /// <summary>Returns the current document for explicit persistence.</summary>
    public IGameConfiguration Export()
    {
        if (_current.Camera.Sensitivity <= 0f)
            throw new InvalidOperationException(
                "Camera sensitivity must be greater than zero before saving.");

        return _current;
    }

    /// <summary>Replaces the graphics portion of the current document and returns the previous document.</summary>
    public CyASettings ReplaceGraphics(CyAGraphicsSettings graphics)
    {
        CyASettings previous = _current;
        _current = new CyASettings(_current.Camera, graphics);
        return previous;
    }

    /// <summary>Restores a previously returned settings document (transaction rollback).</summary>
    public void Restore(CyASettings previous) => _current = previous;
}