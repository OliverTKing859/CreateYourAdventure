using CyA.Source.Core;
using CyA.Source.Module.Model.Definition;
using CyA.Source.Module.Model.Registry;
using Xunit;

namespace CyA.Tests;

/// <summary>
/// Exercises the model domain: model JSON registration and inheritance resolution.
/// </summary>
public sealed class ModelRegistryTests
{
    private static ResourceProvenance Provenance(string source) => new("createyouradventure", source);

    [Fact]
    public void ModelInheritanceResolvesAllSixFaces()
    {
        ModelRegistry models = new();
        Assert.True(models.RegisterModelJson(
            """{"schemaVersion":1,"id":"tke:model/block/cube_all","geometry":"cube","faces":{"up":{"materialSlot":"all","uv":[0,0,1,1]},"down":{"materialSlot":"all","uv":[0,0,1,1]},"north":{"materialSlot":"all","uv":[0,0,1,1]},"south":{"materialSlot":"all","uv":[0,0,1,1]},"east":{"materialSlot":"all","uv":[0,0,1,1]},"west":{"materialSlot":"all","uv":[0,0,1,1]}}}""",
            Provenance("engine://models/blocks/cube_all.json")).Succeeded);
        Assert.True(models.RegisterModelJson(
            """{"schemaVersion":1,"id":"createyouradventure:model/block/grass_block","parent":"tke:model/block/cube_all","faces":{"up":{"materialSlot":"top","uv":[0,0,1,1]},"down":{"materialSlot":"bottom","uv":[0,0,1,1]}}}""",
            Provenance("game://models/blocks/grass_block.json")).Succeeded);

        Assert.True(models.ResolveAll().Succeeded);

        Assert.True(models.TryGetResolved("createyouradventure:model/block/grass_block", out ResolvedModel model));
        Assert.Equal(6, model.Faces.Count);
        Assert.Equal("top", model.Faces[ModelFace.Up].MaterialSlot);
        Assert.Equal("bottom", model.Faces[ModelFace.Down].MaterialSlot);
        Assert.Equal("all", model.Faces[ModelFace.North].MaterialSlot); // inherited from the parent
        Assert.Equal("all", model.Faces[ModelFace.West].MaterialSlot);  // inherited from the parent
    }
}