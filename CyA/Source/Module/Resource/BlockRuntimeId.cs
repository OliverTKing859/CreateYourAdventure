namespace CyA.Source.Module.Resource;

/// <summary>
/// A process-local block handle. This value is not a persistent identity.
/// </summary>
/// <remarks>
/// Runtime IDs are assigned by CyA's content registry during finalization and are only
/// meaningful for the generation of content that produced them.
/// </remarks>
public readonly record struct BlockRuntimeId(ushort Value)
{
    /// <summary>The runtime handle of the air block; content finalization pins air to 0.</summary>
    public static BlockRuntimeId Air => new(0);
}