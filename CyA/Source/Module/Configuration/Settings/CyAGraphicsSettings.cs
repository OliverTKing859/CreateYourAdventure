using TKingEngine.API.Module.Texture;

namespace CyA.Source.Module.Configuration.Settings;

/// <summary>CyA-owned global graphics defaults; TKE only receives the resulting generic sampler profile.</summary>
internal sealed class CyAGraphicsSettings
{
    public CyAGraphicsSettings(
        int mipmapStrength,
        TextureMipmapFilter mipmapFilter,
        int anisotropy,
        TextureFilter magnificationFilter,
        TextureFilter minificationFilter)
    {
        if (mipmapStrength is < 0 or > 4) throw new ArgumentOutOfRangeException(nameof(mipmapStrength));
        if (anisotropy is not (0 or 2 or 4 or 8 or 16)) throw new ArgumentOutOfRangeException(nameof(anisotropy));
        if (!Enum.IsDefined(mipmapFilter)) throw new ArgumentOutOfRangeException(nameof(mipmapFilter));
        if (!Enum.IsDefined(magnificationFilter)) throw new ArgumentOutOfRangeException(nameof(magnificationFilter));
        if (!Enum.IsDefined(minificationFilter)) throw new ArgumentOutOfRangeException(nameof(minificationFilter));
        MipmapStrength = mipmapStrength;
        MipmapFilter = mipmapFilter;
        Anisotropy = anisotropy;
        MagnificationFilter = magnificationFilter;
        MinificationFilter = minificationFilter;
    }

    public int MipmapStrength { get; }

    public TextureMipmapFilter MipmapFilter { get; }

    public int Anisotropy { get; }

    public TextureFilter MagnificationFilter { get; }

    public TextureFilter MinificationFilter { get; }

    public TextureSamplerSettings ToSamplerSettings()
        => new(MagnificationFilter, MinificationFilter, MipmapFilter, MipmapStrength, Anisotropy);

    public int GetEffectiveAnisotropy(TextureSamplerCapabilities capabilities)
    {
        if (Anisotropy == 0 || !capabilities.AnisotropySupported)
            return 0;
        foreach (int candidate in new[] { 16, 8, 4, 2 })
            if (candidate <= Anisotropy && candidate <= capabilities.MaximumAnisotropy)
                return candidate;
        return 0;
    }

    public static CyAGraphicsSettings Defaults
        => new(0, TextureMipmapFilter.Nearest, 0, TextureFilter.Nearest, TextureFilter.Nearest);
}
