using CyA.Source.Module.Atlas.Definition;
using CyA.Source.Module.Atlas.Registry;
using Xunit;

namespace CyA.Tests;

/// <summary>
/// Exercises the atlas domain: atlas definition registration and registry lookups.
/// </summary>
public sealed class AtlasRegistryTests
{
    [Fact]
    public void AtlasDefinitionsRoundTripThroughTheRegistry()
    {
        AtlasRegistry atlases = new();
        Assert.True(AtlasDefinition.RegisterMountedJson(
            atlases,
            """{"schemaVersion":1,"atlas":{"id":"createyouradventure:block","type":"block","source":"game://textures/blocks"}}""",
            "game://atlases/block.json").Succeeded);
        Assert.Equal(1, atlases.Count);
        Assert.True(atlases.TryGet("createyouradventure:block", out AtlasDefinition definition));
        Assert.Equal("block", definition.Type);
        Assert.Equal("game://textures/blocks", definition.Source);
        Assert.Single(atlases.GetEntries());
    }
}