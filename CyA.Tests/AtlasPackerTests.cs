using CyA.Source.Module.Atlas.Definition;
using CyA.Source.Module.Atlas.Packer;
using CyA.Source.Module.Atlas.Packer.Packing;
using TKingEngine.API.Module.Texture;
using Xunit;

namespace CyA.Tests;

public sealed class AtlasPackerTests
{
    private static AtlasDefinition Definition(int maxWidth = 128, int maxHeight = 128, int padding = 4, int maxMip = 2)
        => new("cya:block", "block", "game://textures/blocks", padding, maxWidth, maxHeight, maxMip);

    [Fact]
    public void PackingIsDeterministicRegardlessOfInputEnumerationOrder()
    {
        AtlasSourceTexture red = Solid("cya:red", 8, 8, [255, 0, 0, 255]);
        AtlasSourceTexture green = Solid("cya:green", 4, 8, [0, 255, 0, 255]);

        PackedAtlas first = AtlasPacker.Pack(Definition(), [red, green]);
        PackedAtlas second = AtlasPacker.Pack(Definition(), [green, red]);

        Assert.Equal(first.Regions.OrderBy(x => x.Key.ToString()).Select(x => x.Value),
            second.Regions.OrderBy(x => x.Key.ToString()).Select(x => x.Value));
        Assert.Equal(first.Pages[0].MipLevels.Select(x => x.Rgba8.ToArray()),
            second.Pages[0].MipLevels.Select(x => x.Rgba8.ToArray()));
    }

    [Fact]
    public void RegionsHavePaddingAndNormalizedUvTransform()
    {
        PackedAtlas atlas = AtlasPacker.Pack(Definition(padding: 4), [Solid("cya:stone", 8, 4, [90, 80, 70, 255])]);
        AtlasRegion region = atlas.Regions["cya:stone"];

        Assert.Equal(4, region.ContentRectangle.X - region.PaddedRectangle.X);
        Assert.Equal(4, region.ContentRectangle.Y - region.PaddedRectangle.Y);
        Assert.Equal(8f / atlas.Pages[0].MipLevels[0].Width, region.Uv.Width);
        Assert.Equal(4f / atlas.Pages[0].MipLevels[0].Height, region.Uv.Height);
        Assert.Equal((region.Uv.U, region.Uv.V), region.Uv.Transform(0, 0));
        Assert.Equal((region.Uv.U + region.Uv.Width, region.Uv.V + region.Uv.Height), region.Uv.Transform(1, 1));
    }

    [Fact]
    public void EachMipLevelIsGeneratedPerRegionAndDoesNotMixSolidNeighbors()
    {
        AtlasSourceTexture red = Solid("cya:red", 8, 8, [255, 0, 0, 255]);
        AtlasSourceTexture blue = Solid("cya:blue", 8, 8, [0, 0, 255, 255]);
        PackedAtlas atlas = AtlasPacker.Pack(Definition(maxWidth: 32, maxHeight: 16, padding: 4, maxMip: 2), [red, blue]);

        Assert.Single(atlas.Pages);
        foreach (AtlasMipLevel mip in atlas.Pages[0].MipLevels)
        {
            Assert.Contains(mip.Rgba8.ToArray().Chunk(4), pixel => pixel.SequenceEqual(new byte[] { 255, 0, 0, 255 }));
            Assert.Contains(mip.Rgba8.ToArray().Chunk(4), pixel => pixel.SequenceEqual(new byte[] { 0, 0, 255, 255 }));
            Assert.DoesNotContain(mip.Rgba8.ToArray().Chunk(4), pixel =>
                pixel[0] != 0 && pixel[2] != 0);
        }
    }

    [Fact]
    public void SmallTexturesClampMipDimensionsToOne()
    {
        PackedAtlas atlas = AtlasPacker.Pack(Definition(maxMip: 4), [Solid("cya:pixel", 1, 1, [2, 4, 6, 255])]);

        Assert.Equal(5, atlas.Pages[0].MipLevels.Count);
        Assert.All(atlas.Pages[0].MipLevels, mip => Assert.True(mip.Width >= 1 && mip.Height >= 1));
        Assert.Equal(0, atlas.Regions["cya:pixel"].MaxSafeMipLevel);
    }

    [Fact]
    public void AtlasMipAndAnisotropyAreRestrictedByGutterSize()
    {
        AtlasDefinition definition = Definition(padding: 16, maxMip: 4);
        AtlasRegion region = AtlasPacker.Pack(definition, [Solid("cya:tile", 32, 32, [1, 2, 3, 255])])
            .Regions["cya:tile"];
        TextureSamplerSettings requested = new(
            TextureFilter.Linear, TextureFilter.Linear, TextureMipmapFilter.Linear, 4, 16);

        TextureSamplerSettings safe = region.RestrictSampler(requested);

        Assert.Equal(0, safe.MaxMipLevel);
        Assert.Equal(16f, safe.Anisotropy);
        Assert.Equal(2, region.RestrictSampler(new TextureSamplerSettings(
            TextureFilter.Linear, TextureFilter.Linear, TextureMipmapFilter.Linear, 4, 4)).MaxMipLevel);
    }

    [Fact]
    public void TransparentEdgeDilationCopiesRgbaBoundaryIntoPadding()
    {
        byte[] pixels = [220, 40, 10, 0, 30, 180, 60, 255];
        AtlasSourceTexture source = new("cya:alpha", 2, 1, pixels);
        PackedAtlas atlas = AtlasPacker.Pack(Definition(padding: 1, maxMip: 0), [source]);
        AtlasRegion region = atlas.Regions[source.Id];
        AtlasMipLevel level = atlas.Pages[0].MipLevels[0];
        int paddedEdge = (region.ContentRectangle.Y * (int)level.Width + region.ContentRectangle.X - 1) * 4;

        Assert.Equal(new byte[] { 220, 40, 10, 0 }, level.Rgba8.Span.Slice(paddedEdge, 4).ToArray());
    }

    [Fact]
    public void OversizedSourcesUseAdditionalPages()
    {
        PackedAtlas atlas = AtlasPacker.Pack(Definition(maxWidth: 16, maxHeight: 16, padding: 4, maxMip: 0),
        [
            Solid("cya:a", 8, 8, [1, 2, 3, 255]),
            Solid("cya:b", 8, 8, [4, 5, 6, 255])
        ]);

        Assert.Equal(2, atlas.Pages.Count);
        Assert.NotEqual(atlas.Regions["cya:a"].Page, atlas.Regions["cya:b"].Page);
    }

    [Fact]
    public void InvalidPixelLengthIsRejected()
    {
        AtlasSourceTexture invalid = new("cya:bad", 2, 2, new byte[15]);
        Assert.Throws<ArgumentException>(() => AtlasPacker.Pack(Definition(), [invalid]));
    }

    private static AtlasSourceTexture Solid(string id, uint width, uint height, byte[] color)
    {
        byte[] pixels = new byte[checked((int)(width * height * 4))];
        for (int offset = 0; offset < pixels.Length; offset += 4)
            Buffer.BlockCopy(color, 0, pixels, offset, 4);
        return new AtlasSourceTexture(id, width, height, pixels);
    }
}
