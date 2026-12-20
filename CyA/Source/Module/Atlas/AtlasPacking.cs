using CyA.Source.Module.Resource;
using TKingEngine.API.Module.Texture;

namespace CyA.Source.Module.Atlas;

internal sealed record AtlasSourceTexture(ResourceId Id, uint Width, uint Height, ReadOnlyMemory<byte> Rgba8);

internal readonly record struct AtlasPixelRect(int X, int Y, int Width, int Height);

internal readonly record struct AtlasUvTransform(float U, float V, float Width, float Height)
{
    public (float U, float V) Transform(float localU, float localV)
        => (U + localU * Width, V + localV * Height);
}

internal sealed record AtlasRegion(
    ResourceId TextureId,
    ResourceId AtlasId,
    int Page,
    AtlasPixelRect PaddedRectangle,
    AtlasPixelRect ContentRectangle,
    AtlasUvTransform Uv,
    uint OriginalWidth,
    uint OriginalHeight,
    int MaxSafeMipLevel)
{
    public TextureSamplerSettings RestrictSampler(TextureSamplerSettings requested)
    {
        int gutter = Math.Max(0, ContentRectangle.X - PaddedRectangle.X);
        int anisotropyFootprint = Math.Max(1, (int)MathF.Ceiling(requested.Anisotropy));
        int gutterSafeMip = gutter < anisotropyFootprint ? 0 : FloorLog2(gutter / anisotropyFootprint);
        int mipLevel = Math.Min(requested.MaxMipLevel, Math.Min(MaxSafeMipLevel, gutterSafeMip));
        float availableFootprint = gutter >> mipLevel;
        float anisotropy = requested.Anisotropy;
        if (anisotropy > availableFootprint)
            anisotropy = new[] { 16, 8, 4, 2 }
                .Where(value => value <= requested.Anisotropy && value <= availableFootprint)
                .Select(static value => (float)value)
                .FirstOrDefault();

        return new TextureSamplerSettings(
            requested.MagnificationFilter,
            requested.MinificationFilter,
            requested.MipmapFilter,
            mipLevel,
            anisotropy,
            requested.AddressU,
            requested.AddressV,
            requested.AddressW);
    }

    private static int FloorLog2(int value)
    {
        int result = 0;
        while (value > 1) { value >>= 1; result++; }
        return result;
    }
}

internal sealed record AtlasMipLevel(uint Width, uint Height, ReadOnlyMemory<byte> Rgba8);

internal sealed record AtlasPage(IReadOnlyList<AtlasMipLevel> MipLevels);

internal sealed record PackedAtlas(IReadOnlyList<AtlasPage> Pages, IReadOnlyDictionary<ResourceId, AtlasRegion> Regions);
