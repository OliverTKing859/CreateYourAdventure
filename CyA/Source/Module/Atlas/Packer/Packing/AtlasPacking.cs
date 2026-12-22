using CyA.Source.Module.Texture;
using TKingEngine.API.Module.Texture;

namespace CyA.Source.Module.Atlas.Packer.Packing;

internal sealed record AtlasSourceTexture(string Id, uint Width, uint Height, ReadOnlyMemory<byte> Rgba8);

internal readonly record struct AtlasPixelRect(int X, int Y, int Width, int Height);

internal readonly record struct AtlasUvTransform(float U, float V, float Width, float Height)
{
    public (float U, float V) Transform(float localU, float localV)
        => (U + localU * Width, V + localV * Height);
}

internal sealed record AtlasRegion(
    string TextureId,
    string AtlasId,
    int Page,
    AtlasPixelRect PaddedRectangle,
    AtlasPixelRect ContentRectangle,
    AtlasUvTransform Uv,
    uint OriginalWidth,
    uint OriginalHeight,
    int MaxSafeMipLevel)
{
    /// <summary>The unpadded border width around the region content.</summary>
    public int Gutter => Math.Max(0, ContentRectangle.X - PaddedRectangle.X);

    /// <summary>
    /// Restricts the given sampler settings for this region. The restriction semantics are owned
    /// by the Texture domain; this region supplies its atlas-specific geometry.
    /// </summary>
    public TextureSamplerSettings RestrictSampler(TextureSamplerSettings requested)
        => TextureSamplerRestriction.Restrict(requested, Gutter, MaxSafeMipLevel);
}

internal sealed record AtlasMipLevel(uint Width, uint Height, ReadOnlyMemory<byte> Rgba8);

internal sealed record AtlasPage(IReadOnlyList<AtlasMipLevel> MipLevels);

internal sealed record PackedAtlas(IReadOnlyList<AtlasPage> Pages, IReadOnlyDictionary<string, AtlasRegion> Regions);
