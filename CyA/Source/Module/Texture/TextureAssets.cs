using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using CyA.Source.Core;
using CyA.Source.Module.Texture.Definition;
using CyA.Source.Module.Texture.Registry;
using TKingEngine.API.Core.Game;
using TKingEngine.API.Infrastructure.Logger.Category;
using TKingEngine.API.Module.Assets;
using TKingEngine.API.Module.Texture;

namespace CyA.Source.Module.Texture;

/// <summary>
/// Runtime face of the Texture domain: texture content registration, texture identity lookup by
/// asset path, texture asset resolution, texture image loading, GPU texture creation, and
/// fallback texture configuration.
/// </summary>
/// <remarks>
/// The Texture domain owns texture-specific operations; GPU texture creation is performed here
/// through the engine asset facade so other domains (for example Atlas) reach texture operations
/// through this CyA domain-facing contract instead of the engine directly.
/// </remarks>
internal sealed class TextureAssets
{
    private readonly TextureRegistry _registry;
    private readonly Dictionary<string, string> _textureIdsByAssetPath = new(StringComparer.OrdinalIgnoreCase);
    private IGameContext _game = null!;

    public TextureAssets(TextureRegistry registry) => _registry = registry;

    public void Initialize(IGameContext game) => _game = game;

    /// <summary>Registers all mounted texture definitions and indexes them by asset path.</summary>
    public void RegisterContent()
    {
        foreach (MountedAssetFile textureDefinitionFile in _game.Assets.EnumerateFiles("game://textures/blocks", "*.json"))
        {
            string json = _game.Assets.LoadText(textureDefinitionFile.AssetPath);
            EnsureRegistered(_registry.RegisterTextureJson(
                json,
                new ResourceProvenance(ReadProvider(json), textureDefinitionFile.AssetPath)));
        }
        foreach (TextureDefinition entry in _registry.GetEntries())
            _textureIdsByAssetPath[entry.AssetPath] = entry.Id;
    }

    /// <summary>Tries to look up the registered texture identity of a mounted asset path.</summary>
    public bool TryGetTextureIdByAssetPath(string assetPath, [MaybeNullWhen(false)] out string textureId)
        => _textureIdsByAssetPath.TryGetValue(assetPath, out textureId);

    /// <summary>Tries to look up a texture definition by its canonical identifier.</summary>
    public bool TryGetDefinition(string textureId, out TextureDefinition definition) => _registry.TryGet(textureId, out definition);

    /// <summary>Resolves a mounted texture asset path to an engine texture.</summary>
    public TextureResolution Resolve(string path) => _game.Assets.ResolveTexture(path);

    /// <summary>Loads and decodes a mounted texture image.</summary>
    public TextureImageData LoadImage(string path) => _game.Assets.LoadTextureImage(path);

    /// <summary>Creates a GPU texture from CPU image data through the engine asset facade.</summary>
    public ITexture CreateGpuTexture(string name, TextureImageData image) => _game.Assets.CreateTexture(name, image);

    /// <summary>Returns the configured engine fallback texture.</summary>
    public ITexture GetFallbackTexture() => _game.Assets.GetFallbackTexture();

    /// <summary>Configures the engine fallback texture from the debug block texture.</summary>
    public void ConfigureFallbackTexture()
    {
        TextureResolution fallback = _game.Assets.ResolveTexture("game://textures/blocks/debug_block.png");
        if (fallback.IsFallback)
            _game.Logger.Warn(LogCategory.Game, nameof(TextureAssets), $"Debug texture unavailable: {fallback.Diagnostic}");
        else
            _game.Assets.SetFallbackTexture(fallback.Texture);
    }

    private static string ReadProvider(string json)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            string? id = document.RootElement.GetProperty("id").GetString();
            return IDSwapper.TryGetNamespace(id, out string resourceNamespace)
                ? resourceNamespace
                : "game";
        }
        catch (JsonException)
        {
            return "game";
        }
        catch (KeyNotFoundException)
        {
            return "game";
        }
        catch (InvalidOperationException)
        {
            return "game";
        }
    }

    private static void EnsureRegistered(RegistrationResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException($"Content registration failed: {result.Diagnostic?.Code}: {result.Diagnostic?.Message}");
    }
}