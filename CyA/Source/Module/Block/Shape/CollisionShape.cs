namespace CyA.Source.Module.Block.Shape
{
    /// <summary>
    /// Defines the collision shape type for blocks.
    /// Determines how blocks interact with entities and raycasts.
    /// </summary>
    public enum CollisionShape : byte
    {
        /// <summary>No collision — entities pass through freely. Used for air, flowers, tall grass.</summary>
        None,

        /// <summary>Full 1x1x1 block collision. Used for most solid blocks: dirt, stone, ores, wood.</summary>
        Full,

        /// <summary></summary>
        VerticalSlab,
        /// <summary></summary>
        Slab,

        /// <summary></summary>
        Stairs,
        /// <summary></summary>
        Corner,

        /// <summary></summary>
        Fence,
        /// <summary></summary>
        Wall,

        /// <summary>Custom collision shape defined separately. Used for stairs, slabs, fences, or complex shapes.</summary>
        Custom
    }
}
