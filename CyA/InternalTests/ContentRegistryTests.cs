using CyA.Source.Module.Resource;
using Xunit;

namespace CyA.Test;

/// <summary>
/// Exercises CyA's own content registry: JSON parsing, dependency validation, finalization,
/// and the CyA-local identifier and runtime-ID system.
/// </summary>
public sealed class ContentRegistryTests
{
    private static ResourceProvenance Provenance(string source) => new("createyouradventure", source);

    [Fact]
    public void LegacyNamespaceIsUnifiedToCanonicalNamespace()
    {
        Assert.Equal(ResourceId.Parse("createyouradventure:texture/block/dirt"), ResourceId.Parse("cya:texture/block/dirt"));
        Assert.Equal("createyouradventure", ResourceId.Parse("cya:block").Namespace);
        Assert.Equal("createyouradventure:block", ResourceId.Parse("cya:block").ToString());
        Assert.False(ResourceId.TryParse("no-separator", out _));
        Assert.False(ResourceId.TryParse("createyouradventure:", out _));
    }

    [Fact]
    public void IdSwapperAssignsSequentialIdsAndResolvesBack()
    {
        IDSwapper swapper = new();
        Assert.Equal((ushort)0, swapper.Register("createyouradventure:air"));
        Assert.Equal((ushort)1, swapper.Register("createyouradventure:stone"));
        Assert.True(swapper.TryResolve(1, out string key));
        Assert.Equal("createyouradventure:stone", key);
        Assert.False(swapper.TryResolve(9, out _));
        Assert.Throws<KeyNotFoundException>(() => swapper.Resolve(9));
        Assert.Throws<ArgumentException>(() => swapper.Register("createyouradventure:air"));
    }

    [Fact]
    public void TextureAndMaterialJsonAreParsedAndValidated()
    {
        ContentRegistry content = new();
        Assert.True(content.RegisterTextureJson(
            """{"schemaVersion":1,"id":"createyouradventure:texture/block/dirt","asset":"game://textures/blocks/dirt.png"}""",
            Provenance("game://textures/blocks/dirt.json")).Succeeded);
        Assert.True(content.Textures.TryGet(ResourceId.Parse("createyouradventure:texture/block/dirt"), out TextureDefinition texture));
        Assert.Equal("game://textures/blocks/dirt.png", texture.AssetPath);

        Assert.True(content.RegisterMaterialJson(
            """{"schemaVersion":1,"id":"createyouradventure:material/dirt","renderLayer":"opaque","textures":{"albedo":"createyouradventure:texture/block/dirt"}}""",
            Provenance("game://materials/blocks/dirt.json")).Succeeded);
        Assert.False(content.RegisterMaterialJson(
            """{"schemaVersion":1,"id":"createyouradventure:material/no_albedo","renderLayer":"opaque","textures":{}}""",
            Provenance("game://materials/blocks/x.json")).Succeeded);
        Assert.False(content.RegisterTextureJson(
            """{"schemaVersion":2,"id":"createyouradventure:texture/bad","asset":"game://a.png"}""",
            Provenance("game://a.json")).Succeeded);
    }

    [Fact]
    public void ModelInheritanceResolvesAllSixFaces()
    {
        ContentRegistry content = new();
        Assert.True(content.RegisterModelJson(
            """{"schemaVersion":1,"id":"tke:model/block/cube_all","geometry":"cube","faces":{"up":{"materialSlot":"all","uv":[0,0,1,1]},"down":{"materialSlot":"all","uv":[0,0,1,1]},"north":{"materialSlot":"all","uv":[0,0,1,1]},"south":{"materialSlot":"all","uv":[0,0,1,1]},"east":{"materialSlot":"all","uv":[0,0,1,1]},"west":{"materialSlot":"all","uv":[0,0,1,1]}}}""",
            Provenance("engine://models/blocks/cube_all.json")).Succeeded);
        Assert.True(content.RegisterModelJson(
            """{"schemaVersion":1,"id":"createyouradventure:model/block/grass_block","parent":"tke:model/block/cube_all","faces":{"up":{"materialSlot":"top","uv":[0,0,1,1]},"down":{"materialSlot":"bottom","uv":[0,0,1,1]}}}""",
            Provenance("game://models/blocks/grass_block.json")).Succeeded);

        RegistrationResult finalized = content.Finalize(ResourceId.Parse("createyouradventure:air"));
        Assert.False(finalized.Succeeded); // Air is required; registered below.
        Assert.True(content.RegisterBlockJson(
            """{"schemaVersion":1,"id":"createyouradventure:air","properties":{"solid":false,"opaque":false,"replaceable":true,"render":"none","collision":"none","occlusion":"none"}}""",
            Provenance("game://blocks/air.json")).Succeeded);
        finalized = content.Finalize(ResourceId.Parse("createyouradventure:air"));
        Assert.True(finalized.Succeeded);

        Assert.True(content.TryGetResolvedModel(ResourceId.Parse("createyouradventure:model/block/grass_block"), out ResolvedModel model));
        Assert.Equal(6, model.Faces.Count);
        Assert.Equal("top", model.Faces[ModelFace.Up].MaterialSlot);
        Assert.Equal("bottom", model.Faces[ModelFace.Down].MaterialSlot);
        Assert.Equal("all", model.Faces[ModelFace.North].MaterialSlot); // inherited from the parent
        Assert.Equal("all", model.Faces[ModelFace.West].MaterialSlot);  // inherited from the parent
    }

    [Fact]
    public void FinalizePinsAirToZeroAndAssignsDeterministicRuntimeIds()
    {
        ContentRegistry content = new();
        Assert.True(content.RegisterTextureJson(
            """{"schemaVersion":1,"id":"createyouradventure:texture/block/dirt","asset":"game://textures/blocks/dirt.png"}""",
            Provenance("game://textures/blocks/dirt.json")).Succeeded);
        Assert.True(content.RegisterMaterialJson(
            """{"schemaVersion":1,"id":"createyouradventure:material/dirt","renderLayer":"opaque","textures":{"albedo":"createyouradventure:texture/block/dirt"}}""",
            Provenance("game://materials/blocks/dirt.json")).Succeeded);
        Assert.True(content.RegisterModelJson(
            """{"schemaVersion":1,"id":"tke:model/block/cube_all","geometry":"cube","faces":{"up":{"materialSlot":"all","uv":[0,0,1,1]},"down":{"materialSlot":"all","uv":[0,0,1,1]},"north":{"materialSlot":"all","uv":[0,0,1,1]},"south":{"materialSlot":"all","uv":[0,0,1,1]},"east":{"materialSlot":"all","uv":[0,0,1,1]},"west":{"materialSlot":"all","uv":[0,0,1,1]}}}""",
            Provenance("engine://models/blocks/cube_all.json")).Succeeded);
        Assert.True(content.RegisterBlockJson(
            """{"schemaVersion":1,"id":"createyouradventure:air","properties":{"solid":false,"opaque":false,"replaceable":true,"render":"none","collision":"none","occlusion":"none"}}""",
            Provenance("game://blocks/air.json")).Succeeded);
        Assert.True(content.RegisterBlockJson(
            """{"schemaVersion":1,"id":"createyouradventure:stone","properties":{"solid":true,"opaque":true,"replaceable":false,"render":"model","collision":"full","occlusion":"full"},"model":"tke:model/block/cube_all","materials":{"all":"createyouradventure:material/dirt"}}""",
            Provenance("game://blocks/stone.json")).Succeeded);

        Assert.True(content.Finalize(ResourceId.Parse("createyouradventure:air")).Succeeded);
        Assert.Equal(2, content.Blocks.Count);
        Assert.True(content.Blocks.TryGetRuntimeId(ResourceId.Parse("createyouradventure:air"), out BlockRuntimeId airId));
        Assert.Equal(BlockRuntimeId.Air, airId);
        Assert.True(content.Blocks.TryGetRuntimeId(ResourceId.Parse("createyouradventure:stone"), out BlockRuntimeId stoneId));
        Assert.Equal((ushort)1, stoneId.Value);
        Assert.True(content.Blocks.TryGet(stoneId, out BlockDefinition stone));
        Assert.Equal(ResourceId.Parse("createyouradventure:stone"), stone.Id);
        Assert.False(content.Blocks.TryGetRuntimeId(ResourceId.Parse("createyouradventure:missing"), out _));
    }

    [Fact]
    public void DuplicateAndMissingDependenciesAreRejected()
    {
        ContentRegistry content = new();
        Assert.True(content.RegisterBlockJson(
            """{"schemaVersion":1,"id":"createyouradventure:air","properties":{"solid":false,"opaque":false,"replaceable":true,"render":"none","collision":"none","occlusion":"none"}}""",
            Provenance("game://blocks/air.json")).Succeeded);
        Assert.False(content.RegisterBlockJson(
            """{"schemaVersion":1,"id":"createyouradventure:air","properties":{"solid":false,"opaque":false,"replaceable":true,"render":"none","collision":"none","occlusion":"none"}}""",
            Provenance("game://blocks/air.json")).Succeeded);

        // A block whose model is missing must fail finalization.
        Assert.True(content.RegisterBlockJson(
            """{"schemaVersion":1,"id":"createyouradventure:dirt","properties":{"solid":true,"opaque":true,"replaceable":false,"render":"model","collision":"full","occlusion":"full"},"model":"createyouradventure:model/nope","materials":{"all":"createyouradventure:material/dirt"}}""",
            Provenance("game://blocks/dirt.json")).Succeeded);
        RegistrationResult result = content.Finalize(ResourceId.Parse("createyouradventure:air"));
        Assert.False(result.Succeeded);
        Assert.Equal("block.model_missing", result.Diagnostic!.Code);
    }

    [Fact]
    public void CustomResourcesRoundTripThroughTheRegistry()
    {
        ContentRegistry content = new();
        ResourceId id = ResourceId.Parse("createyouradventure:block");
        Assert.True(content.RegisterCustom(id, "atlas-definition", Provenance("game://atlases/block.json")).Succeeded);
        IReadOnlyResourceRegistry<string> custom = content.GetCustomResources<string>();
        Assert.Equal(1, custom.Count);
        Assert.True(custom.TryGet(id, out string definition));
        Assert.Equal("atlas-definition", definition);
        Assert.Single(custom.GetEntries());
    }
}