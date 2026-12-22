using CyA.Source.Module.Core;
using Xunit;

namespace CyA.Test;

/// <summary>
/// Exercises CyA's unified identity and runtime ID system: namespace normalization, parsing and
/// validation, canonical identity representation, and deterministic runtime ID assignment.
/// </summary>
public sealed class IDSwapperTests
{
    [Fact]
    public void LegacyNamespaceIsUnifiedToCanonicalNamespace()
    {
        Assert.Equal(IDSwapper.Parse("createyouradventure:texture/block/dirt"), IDSwapper.Parse("cya:texture/block/dirt"));
        Assert.True(IDSwapper.TryGetNamespace("cya:block", out string resourceNamespace));
        Assert.Equal("createyouradventure", resourceNamespace);
        Assert.Equal("createyouradventure:block", IDSwapper.Parse("cya:block"));
        Assert.False(IDSwapper.TryParse("no-separator", out _));
        Assert.False(IDSwapper.TryParse("createyouradventure:", out _));
    }

    [Fact]
    public void IdSwapperAssignsSequentialIdsAndResolvesBack()
    {
        IDSwapper swapper = new();
        Assert.Equal((ushort)0, swapper.Register("createyouradventure:air"));
        Assert.Equal((ushort)1, swapper.Register("createyouradventure:stone"));
        Assert.True(swapper.TryResolve(1, out string? key));
        Assert.Equal("createyouradventure:stone", key);
        Assert.False(swapper.TryResolve(9, out _));
        Assert.Throws<KeyNotFoundException>(() => swapper.Resolve(9));
        Assert.Throws<ArgumentException>(() => swapper.Register("createyouradventure:air"));

        // Legacy spellings register as their canonical identity.
        IDSwapper normalized = new();
        Assert.Equal((ushort)0, normalized.Register("cya:air"));
        Assert.Throws<ArgumentException>(() => normalized.Register("createyouradventure:air"));
        Assert.True(normalized.TryResolve(0, out string? canonical));
        Assert.Equal("createyouradventure:air", canonical);
    }
}