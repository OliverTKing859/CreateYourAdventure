using CyA.Source.Core;
using CyA.Source.Module.Material.Definition;
using CyA.Source.Module.Material.Registry;
using Xunit;

namespace CyA.Tests;

/// <summary>
/// Exercises the material domain: material JSON parsing, validation, and registry lookups.
/// </summary>
public sealed class MaterialRegistryTests
{
    private static ResourceProvenance Provenance(string source) => new("createyouradventure", source);

    [Fact]
    public void MaterialJsonIsParsedAndValidated()
    {
        MaterialRegistry materials = new();
        Assert.True(materials.RegisterMaterialJson(
            """{"schemaVersion":1,"id":"createyouradventure:material/dirt","renderLayer":"opaque","textures":{"albedo":"createyouradventure:texture/block/dirt"}}""",
            Provenance("game://materials/blocks/dirt.json")).Succeeded);
        Assert.False(materials.RegisterMaterialJson(
            """{"schemaVersion":1,"id":"createyouradventure:material/no_albedo","renderLayer":"opaque","textures":{}}""",
            Provenance("game://materials/blocks/x.json")).Succeeded);
    }
}