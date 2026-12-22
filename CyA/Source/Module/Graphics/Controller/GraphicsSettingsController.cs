using CyA.Source.Module.Configuration;
using CyA.Source.Module.Configuration.Settings;
using CyA.Source.Module.Material;
using CyA.Source.Module.Texture;
using TKingEngine.API.Core.Game;
using TKingEngine.API.Module.Material;
using TKingEngine.API.Module.Texture;

namespace CyA.Source.Module.Graphics.Controller;

/// <summary>
/// Owns the graphics settings transaction: sampler preparation, pending state, application,
/// persistence, and rollback of runtime graphics settings across the managed material slots.
/// </summary>
/// <remarks>
/// Atlas-specific sampler restriction is delegated to the Texture domain through
/// <see cref="TextureSamplerRestriction"/> and the atlas sampler source contract; the managed
/// material collection is owned by the Material domain.
/// </remarks>
internal sealed class GraphicsSettingsController
{
    private readonly GameSettings _settings;
    private readonly MaterialAssets _materials;
    private readonly IAtlasSamplerSource _atlasSource;
    private IGameContext _game = null!;
    private PendingGraphicsSettingsChange? _pending;
    private RuntimeSettingsChangeResult _result = new(RuntimeSettingsChangeStatus.NoChange);

    public GraphicsSettingsController(GameSettings settings, MaterialAssets materials, IAtlasSamplerSource atlasSource)
    {
        _settings = settings;
        _materials = materials;
        _atlasSource = atlasSource;
    }

    public void Initialize(IGameContext game) => _game = game;

    /// <summary>Result of the most recent runtime graphics-settings request.</summary>
    public RuntimeSettingsChangeResult ChangeResult => _result;

    /// <summary>Applies and persists CyA graphics settings across the active material slots.</summary>
    public RuntimeSettingsChangeResult ApplyGraphicsSettings(CyAGraphicsSettings requested)
    {
        ArgumentNullException.ThrowIfNull(requested);
        if (_pending is not null)
            return _result;
        if (requested.ToSamplerSettings() == _settings.Current.Graphics.ToSamplerSettings())
            return _result = new RuntimeSettingsChangeResult(RuntimeSettingsChangeStatus.NoChange);

        try
        {
            List<SamplerSlotChange> changes = new();
            foreach (IMaterial material in _materials.ManagedMaterials)
            foreach ((string slot, ITexture texture) in material.Textures)
            {
                TextureSamplerSettings previous = material.TextureSampling.TryGetValue(slot, out TextureSamplerSettings? configured)
                    ? configured
                    : TextureSamplerSettings.FromLegacyFilter(texture.Filter);
                TextureSamplerSettings next = TextureSamplerRestriction.RestrictForAtlas(texture, requested.ToSamplerSettings(), _atlasSource);
                changes.Add(new SamplerSlotChange(material, slot, texture, previous, next));
            }

            ITextureSamplerPreparation preparation = _game.Assets.PrepareTextureSamplers(
                changes.Select(static change => change.Next).Distinct().ToArray());
            _pending = new PendingGraphicsSettingsChange(requested, changes, preparation);
            return _result = new RuntimeSettingsChangeResult(
                RuntimeSettingsChangeStatus.Pending,
                "Requested samplers are being prepared on the render thread.");
        }
        catch (Exception exception)
        {
            return _result = new RuntimeSettingsChangeResult(RuntimeSettingsChangeStatus.Failed, exception.Message);
        }
    }

    /// <summary>Completes a pending sampler preparation: applies, persists, or rolls back.</summary>
    public void Update()
    {
        PendingGraphicsSettingsChange? pending = _pending;
        if (pending is null || !pending.Preparation.IsCompleted)
            return;
        _pending = null;

        if (!pending.Preparation.Succeeded)
        {
            _result = new RuntimeSettingsChangeResult(
                RuntimeSettingsChangeStatus.Failed,
                pending.Preparation.Error ?? "Sampler preparation failed.");
            return;
        }

        CyASettings previous = _settings.ReplaceGraphics(pending.Requested);
        RuntimeSettingsChangeResult persistence = _game.Settings.Persist();
        if (persistence.Status is not (RuntimeSettingsChangeStatus.Applied or RuntimeSettingsChangeStatus.NoChange))
        {
            _settings.Restore(previous);
            _result = persistence;
            return;
        }

        try
        {
            foreach (SamplerSlotChange change in pending.Changes)
                change.Material.SetTexture(change.Slot, change.Texture, change.Next);
            _result = new RuntimeSettingsChangeResult(RuntimeSettingsChangeStatus.Applied);
        }
        catch (Exception exception)
        {
            foreach (SamplerSlotChange change in pending.Changes)
                change.Material.SetTexture(change.Slot, change.Texture, change.Previous);
            _settings.Restore(previous);
            _game.Settings.Persist();
            _result = new RuntimeSettingsChangeResult(RuntimeSettingsChangeStatus.Failed, exception.Message);
        }
    }

    private sealed record SamplerSlotChange(
        IMaterial Material,
        string Slot,
        ITexture Texture,
        TextureSamplerSettings Previous,
        TextureSamplerSettings Next);

    private sealed record PendingGraphicsSettingsChange(
        CyAGraphicsSettings Requested,
        IReadOnlyList<SamplerSlotChange> Changes,
        ITextureSamplerPreparation Preparation);
}