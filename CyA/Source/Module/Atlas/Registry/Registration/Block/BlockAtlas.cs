using CyA.Source.Core;
using CyA.Source.Module.Atlas.Definition;
using CyA.Source.Module.Atlas.Packer;
using CyA.Source.Module.Atlas.Packer.Packing;
using CyA.Source.Module.Atlas.Registry;
using CyA.Source.Module.Texture;
using TKingEngine.API.Core.Game;
using TKingEngine.API.Module.Assets;
using TKingEngine.API.Module.Texture;

namespace CyA.Source.Module.Atlas.Registry.Registration.Block;

/// <summary>
/// Owns the block atlas at runtime: atlas definition lookup, source enumeration coordination,
/// source preparation, packing, region generation, and atlas page ownership.
/// </summary>
/// <remarks>
/// Texture operations (image loading, GPU texture creation, texture identity lookup) are
/// performed through the Texture domain's asset contract; the Atlas module owns packing and
/// region/page data only.
/// </remarks>
internal sealed class BlockAtlas : IAtlasSamplerSource
{
    private const string BlockAtlasId = "createyouradventure:block";

    private readonly AtlasRegistry _registry;
    private readonly TextureAssets _textureAssets;
    private readonly List<ITexture> _pages = new();
    private readonly Dictionary<string, AtlasRegion> _regions = new();
    private IGameContext _game = null!;

    public BlockAtlas(AtlasRegistry registry, TextureAssets textureAssets)
    {
        _registry = registry;
        _textureAssets = textureAssets;
    }

    public void Initialize(IGameContext game) => _game = game;

    /// <summary>Builds the block atlas from the registered atlas definition and its mounted sources.</summary>
    public void Build()
    {
        if (!_registry.TryGet(BlockAtlasId, out AtlasDefinition definition))
            throw new InvalidOperationException($"Block atlas '{BlockAtlasId}' is not registered.");

        IDSwapper.TryGetNamespace(BlockAtlasId, out string atlasNamespace);
        string sourcePrefix = definition.Source.TrimEnd('/') + "/";
        List<AtlasSourceTexture> sources = new();
        foreach (MountedAssetFile file in _game.Assets.EnumerateFiles(definition.Source, "*.png"))
        {
            if (!file.AssetPath.StartsWith(sourcePrefix, StringComparison.OrdinalIgnoreCase))
                continue;
            string relativePath = Path.ChangeExtension(file.AssetPath[sourcePrefix.Length..], null)
                .Replace('\\', '/')
                .ToLowerInvariant();
            string textureId;
            if (_textureAssets.TryGetTextureIdByAssetPath(file.AssetPath, out string? registeredId))
                textureId = registeredId;
            else
                textureId = IDSwapper.Create(atlasNamespace, $"{definition.Type}/{relativePath}");
            TextureImageData image = _textureAssets.LoadImage(file.AssetPath);
            TextureImageMipLevel level0 = image.MipLevels[0];
            sources.Add(new AtlasSourceTexture(textureId, level0.Width, level0.Height, level0.Rgba8));
        }

        if (sources.Count == 0)
            throw new InvalidOperationException($"Block atlas '{BlockAtlasId}' source '{definition.Source}' contains no PNG textures.");

        PackedAtlas packed = AtlasPacker.Pack(definition, sources);
        for (int pageIndex = 0; pageIndex < packed.Pages.Count; pageIndex++)
        {
            AtlasPage page = packed.Pages[pageIndex];
            TextureImageMipLevel[] levels = page.MipLevels
                .Select(static mip => new TextureImageMipLevel(mip.Width, mip.Height, mip.Rgba8))
                .ToArray();
            TextureImageData image = new(TKingEngine.API.Module.Texture.Format.TextureFormat.Rgba8Unorm, levels);
            _pages.Add(_textureAssets.CreateGpuTexture($"generated:{BlockAtlasId}/page_{pageIndex}", image));
        }

        foreach ((string textureId, AtlasRegion region) in packed.Regions)
            _regions.Add(textureId, region);
    }

    /// <summary>Tries to look up the atlas region a texture identity was packed into.</summary>
    public bool TryGetRegion(string textureId, out AtlasRegion region)
    {
        if (_regions.TryGetValue(textureId, out AtlasRegion? found))
        {
            region = found;
            return true;
        }
        region = null!;
        return false;
    }

    /// <summary>The GPU atlas page textures in page order.</summary>
    public IReadOnlyList<ITexture> Pages => _pages;

    /// <summary>Finds the page index containing the given GPU texture (Texture sampler restriction contract).</summary>
    public int FindPage(ITexture texture)
        => _pages.FindIndex(candidate => ReferenceEquals(candidate, texture));

    /// <summary>Returns the restriction geometry of every region on the given page (Texture sampler restriction contract).</summary>
    public IReadOnlyList<AtlasRegionGeometry> GetRegions(int pageIndex)
        => _regions.Values
            .Where(region => region.Page == pageIndex)
            .Select(region => new AtlasRegionGeometry(region.Gutter, region.MaxSafeMipLevel))
            .ToArray();
}