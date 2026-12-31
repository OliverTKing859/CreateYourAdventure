using CyA.Source.Core;
using CyA.Source.Module.Texture.Definition;
using CyA.Source.Module.Texture.Registry;
using Xunit;

namespace CyA.Tests;

/// <summary>
/// Exercises the texture domain: texture JSON parsing, validation, and registry lookups.
/// </summary>
public sealed class TextureRegistryTests
{
    private static ResourceProvenance Provenance(string source) => new("createyouradventure", source);

    [Fact]
    public void TextureJsonIsParsedAndValidated()
    {
        TextureRegistry textures = new();
        Assert.True(textures.RegisterTextureJson(
            """{"schemaVersion":1,"id":"createyouradventure:texture/block/dirt","asset":"game://textures/blocks/dirt.png"}""",
            Provenance("game://textures/blocks/dirt.json")).Succeeded);
        Assert.True(textures.TryGet("createyouradventure:texture/block/dirt", out TextureDefinition texture));
        Assert.Equal("game://textures/blocks/dirt.png", texture.AssetPath);
        Assert.False(textures.RegisterTextureJson(
            """{"schemaVersion":2,"id":"createyouradventure:texture/bad","asset":"game://a.png"}""",
            Provenance("game://a.json")).Succeeded);
    }
}