using CyA.Source.Core;
using CyA.Source.Module.Block.Definition;
using CyA.Source.Module.Block.Identification.Runtime;
using CyA.Source.Module.Block.Registry;
using CyA.Source.Module.Material.Definition;
using CyA.Source.Module.Material.Registry;
using CyA.Source.Module.Model.Definition;
using CyA.Source.Module.Model.Registry;
using CyA.Source.Module.Texture.Definition;
using CyA.Source.Module.Texture.Registry;
using Xunit;

namespace CyA.Tests;

/// <summary>
/// Exercises the block domain: block JSON registration, duplicate and dependency rejection,
/// air pinning, and deterministic runtime ID assignment.
/// </summary>
public sealed class BlockRegistryTests
{
    private static ResourceProvenance Provenance(string source) => new("createyouradventure", source);

    [Fact]
    public void FinalizePinsAirToZeroAndAssignsDeterministicRuntimeIds()
    {
        TextureRegistry textures = new();
        MaterialRegistry materials = new();
        ModelRegistry models = new();
        BlockRegistry blocks = new();
        Assert.True(textures.RegisterTextureJson(
            """{"schemaVersion":1,"id":"createyouradventure:texture/block/dirt","asset":"game://textures/blocks/dirt.png"}""",
            Provenance("game://textures/blocks/dirt.json")).Succeeded);
        Assert.True(materials.RegisterMaterialJson(
            """{"schemaVersion":1,"id":"createyouradventure:material/dirt","renderLayer":"opaque","textures":{"albedo":"createyouradventure:texture/block/dirt"}}""",
            Provenance("game://materials/blocks/dirt.json")).Succeeded);
        Assert.True(models.RegisterModelJson(
            """{"schemaVersion":1,"id":"tke:model/block/cube_all","geometry":"cube","faces":{"up":{"materialSlot":"all","uv":[0,0,1,1]},"down":{"materialSlot":"all","uv":[0,0,1,1]},"north":{"materialSlot":"all","uv":[0,0,1,1]},"south":{"materialSlot":"all","uv":[0,0,1,1]},"east":{"materialSlot":"all","uv":[0,0,1,1]},"west":{"materialSlot":"all","uv":[0,0,1,1]}}}""",
            Provenance("engine://models/blocks/cube_all.json")).Succeeded);
        Assert.True(blocks.RegisterBlockJson(
            """{"schemaVersion":1,"id":"createyouradventure:air","properties":{"solid":false,"opaque":false,"replaceable":true,"render":"none","collision":"none","occlusion":"none"}}""",
            Provenance("game://blocks/air.json")).Succeeded);
        Assert.True(blocks.RegisterBlockJson(
            """{"schemaVersion":1,"id":"createyouradventure:stone","properties":{"solid":true,"opaque":true,"replaceable":false,"render":"model","collision":"full","occlusion":"full"},"model":"tke:model/block/cube_all","materials":{"all":"createyouradventure:material/dirt"}}""",
            Provenance("game://blocks/stone.json")).Succeeded);

        Assert.True(models.ResolveAll().Succeeded);
        Assert.True(blocks.Finalize("createyouradventure:air", models, materials).Succeeded);
        Assert.Equal(2, blocks.Count);
        Assert.True(blocks.TryGetRuntimeId("createyouradventure:air", out BlockRuntimeId airId));
        Assert.Equal(BlockRuntimeId.Air, airId);
        Assert.True(blocks.TryGetRuntimeId("createyouradventure:stone", out BlockRuntimeId stoneId));
        Assert.Equal((ushort)1, stoneId.Value);
        Assert.True(blocks.TryGet(stoneId, out BlockDefinition stone));
        Assert.Equal("createyouradventure:stone", stone.Id);
        Assert.False(blocks.TryGetRuntimeId("createyouradventure:missing", out _));
    }

    [Fact]
    public void DuplicateAndMissingDependenciesAreRejected()
    {
        BlockRegistry blocks = new();
        ModelRegistry models = new();
        MaterialRegistry materials = new();
        Assert.True(blocks.RegisterBlockJson(
            """{"schemaVersion":1,"id":"createyouradventure:air","properties":{"solid":false,"opaque":false,"replaceable":true,"render":"none","collision":"none","occlusion":"none"}}""",
            Provenance("game://blocks/air.json")).Succeeded);
        Assert.False(blocks.RegisterBlockJson(
            """{"schemaVersion":1,"id":"createyouradventure:air","properties":{"solid":false,"opaque":false,"replaceable":true,"render":"none","collision":"none","occlusion":"none"}}""",
            Provenance("game://blocks/air.json")).Succeeded);

        // A block whose model is missing must fail finalization.
        Assert.True(blocks.RegisterBlockJson(
            """{"schemaVersion":1,"id":"createyouradventure:dirt","properties":{"solid":true,"opaque":true,"replaceable":false,"render":"model","collision":"full","occlusion":"full"},"model":"createyouradventure:model/nope","materials":{"all":"createyouradventure:material/dirt"}}""",
            Provenance("game://blocks/dirt.json")).Succeeded);
        Assert.True(models.ResolveAll().Succeeded);
        RegistrationResult result = blocks.Finalize("createyouradventure:air", models, materials);
        Assert.False(result.Succeeded);
        Assert.Equal("block.model_missing", result.Diagnostic!.Code);
    }

    [Fact]
    public void FinalizeRequiresTheAirBlock()
    {
        BlockRegistry blocks = new();
        ModelRegistry models = new();
        MaterialRegistry materials = new();
        Assert.True(blocks.RegisterBlockJson(
            """{"schemaVersion":1,"id":"createyouradventure:stone","properties":{"solid":true,"opaque":true,"replaceable":false,"render":"none","collision":"none","occlusion":"none"}}""",
            Provenance("game://blocks/stone.json")).Succeeded);
        Assert.True(models.ResolveAll().Succeeded);
        RegistrationResult result = blocks.Finalize("createyouradventure:air", models, materials);
        Assert.False(result.Succeeded);
        Assert.Equal("block.air_missing", result.Diagnostic!.Code);
    }
}