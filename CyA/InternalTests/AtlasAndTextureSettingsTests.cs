using CyA.Source.Module.Atlas;
using CyA.Source.Module.Configuration.Settings;
using CyA.Source.Module.Resource;
using TKingEngine.API.Core.Game;
using TKingEngine.API.Module.Texture;
using Xunit;

namespace CyA.Test;

public sealed class AtlasAndTextureSettingsTests
{
    [Fact]
    public void AtlasDefinitionParsesNamespacedTypeAndMipSafePackingOptions()
    {
        const string json = """
        {"schemaVersion":1,"atlas":{"id":"cya:block","type":"block","source":"game://textures/blocks","settings":{"padding":8,"max_width":1024,"max_height":512,"max_mip_level":3}}}
        """;

        AtlasDefinition definition = AtlasDefinition.ParseJson(json);

        Assert.Equal(ResourceId.Parse("cya:block"), definition.Id);
        Assert.Equal("block", definition.Type);
        Assert.Equal("game://textures/blocks", definition.Source);
        Assert.Equal(8, definition.Padding);
        Assert.Equal(1024, definition.MaxWidth);
        Assert.Equal(3, definition.MaxMipLevel);
    }

    [Theory]
    [InlineData("textures/blocks")]
    [InlineData("game://../textures")]
    [InlineData("game://textures/./blocks")]
    public void AtlasSourceMustBeMountedAndCannotTraverse(string source)
    {
        string json = "{\"schemaVersion\":1,\"atlas\":{\"id\":\"cya:block\",\"type\":\"block\",\"source\":\"" + source + "\"}}";
        Assert.ThrowsAny<Exception>(() => AtlasDefinition.ParseJson(json));
    }

    [Fact]
    public void GraphicsSettingsPreserveDefaultsAndResolveHardwareAnisotropy()
    {
        CyASettings settings = CyASettings.From(new TestConfiguration(new Dictionary<string, object?>
        {
            ["graphics.mipmap_strength"] = 3,
            ["graphics.mipmap_filter"] = "Linear",
            ["graphics.anisotropy"] = 16,
            ["graphics.magnification_filter"] = "Linear",
            ["graphics.minification_filter"] = "Nearest"
        }));

        Assert.Equal(3, settings.Graphics.MipmapStrength);
        Assert.Equal(TextureMipmapFilter.Linear, settings.Graphics.MipmapFilter);
        Assert.Equal(4, settings.Graphics.GetEffectiveAnisotropy(new TextureSamplerCapabilities(true, 4f)));
        Assert.Equal(0, settings.Graphics.GetEffectiveAnisotropy(new TextureSamplerCapabilities(false, 16f)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void MipmapStrengthOutsideContractIsRejected(int mipLevel)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
                new CyAGraphicsSettings(mipLevel, TextureMipmapFilter.Nearest, 0, TextureFilter.Nearest, TextureFilter.Nearest));
    }

    [Fact]
    public void AuthoredMipChainMustHaveContiguousDimensions()
    {
        Assert.Throws<ArgumentException>(() => new TextureImageData(
            TKingEngine.API.Module.Texture.Format.TextureFormat.Rgba8Unorm,
            [
                new TextureImageMipLevel(16, 8, new byte[16 * 8 * 4]),
                new TextureImageMipLevel(4, 4, new byte[4 * 4 * 4])
            ]));

        TextureImageData valid = new(
            TKingEngine.API.Module.Texture.Format.TextureFormat.Rgba8Unorm,
            [
                new TextureImageMipLevel(4, 4, new byte[4 * 4 * 4]),
                new TextureImageMipLevel(2, 2, new byte[2 * 2 * 4]),
                new TextureImageMipLevel(1, 1, new byte[4])
            ]);
        Assert.Equal(3, valid.MipLevels.Count);
    }

    private sealed class TestConfiguration(IReadOnlyDictionary<string, object?> values) : IGameConfiguration
    {
        public IReadOnlyDictionary<string, object?> Values => values;

        public bool TryGet<T>(string section, string key, out T value)
        {
            value = default!;
            if (!values.TryGetValue($"{section}.{key}", out object? raw) || raw is not T typed)
                return false;
            value = typed;
            return true;
        }
    }
}
