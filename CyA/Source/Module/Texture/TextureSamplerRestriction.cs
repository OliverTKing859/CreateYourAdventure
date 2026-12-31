using TKingEngine.API.Module.Texture;

namespace CyA.Source.Module.Texture;

/// <summary>
/// Per-region atlas geometry consumed by texture sampler restriction. Provided by the Atlas
/// module; the restriction semantics themselves belong to the Texture module.
/// </summary>
/// <param name="Gutter">The unpadded border width around the region content.</param>
/// <param name="MaxSafeMipLevel">The deepest mip level that is safe for this region.</param>
internal readonly record struct AtlasRegionGeometry(int Gutter, int MaxSafeMipLevel);

/// <summary>
/// Atlas-side lookup contract consumed by texture sampler restriction. Implemented by the
/// Atlas module's atlas runtime; the Texture module defines this abstraction so that sampler
/// semantics stay domain-owned without depending on the Atlas module.
/// </summary>
internal interface IAtlasSamplerSource
{
    /// <summary>Finds the atlas page index containing the given GPU texture, or -1 when it is not an atlas page.</summary>
    int FindPage(ITexture texture);

    /// <summary>Returns the restriction geometry of every region located on the given page.</summary>
    IReadOnlyList<AtlasRegionGeometry> GetRegions(int pageIndex);
}

/// <summary>
/// Texture sampler restriction semantics owned by the Texture domain: gutter-safe mip clamping
/// and anisotropy restriction, both per region and across a whole atlas page.
/// </summary>
internal static class TextureSamplerRestriction
{
    /// <summary>
    /// Restricts sampler settings for one atlas region: the mip level may not exceed the
    /// region's safe mip level or the gutter-safe level, and anisotropy is limited by the
    /// available gutter footprint at the resulting mip level.
    /// </summary>
    public static TextureSamplerSettings Restrict(TextureSamplerSettings requested, int gutter, int maxSafeMipLevel)
    {
        int anisotropyFootprint = Math.Max(1, (int)MathF.Ceiling(requested.Anisotropy));
        int gutterSafeMip = gutter < anisotropyFootprint ? 0 : FloorLog2(gutter / anisotropyFootprint);
        int mipLevel = Math.Min(requested.MaxMipLevel, Math.Min(maxSafeMipLevel, gutterSafeMip));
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

    /// <summary>
    /// Restricts sampler settings for every atlas region of the page containing the given GPU
    /// texture. Textures that are not atlas pages pass through unchanged.
    /// </summary>
    public static TextureSamplerSettings RestrictForAtlas(ITexture texture, TextureSamplerSettings requested, IAtlasSamplerSource atlasSource)
    {
        ArgumentNullException.ThrowIfNull(atlasSource);
        int page = atlasSource.FindPage(texture);
        if (page < 0)
            return requested;
        foreach (AtlasRegionGeometry region in atlasSource.GetRegions(page))
            requested = Restrict(requested, region.Gutter, region.MaxSafeMipLevel);
        return requested;
    }

    private static int FloorLog2(int value)
    {
        int result = 0;
        while (value > 1) { value >>= 1; result++; }
        return result;
    }
}