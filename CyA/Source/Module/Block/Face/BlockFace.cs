namespace CyA.Source.Module.Block.Face
{
    /// <summary>
    /// Identifies the six faces of a cubic block.
    /// Used for texture assignment, mesh generation, and neighbor queries.
    /// Corresponds to cardinal directions in 3D space.
    /// </summary>
    public enum BlockFace : byte
    {
        /// <summary>Front face (+Z direction in world space).</summary>
        Front,

        /// <summary>Back face (-Z direction in world space).</summary>
        Back,

        /// <summary>Left face (-X direction in world space).</summary>
        Left,

        /// <summary>Right face (+X direction in world space).</summary>
        Right,

        /// <summary>Top face (+Y direction, points upward).</summary>
        Top,

        /// <summary>Bottom face (-Y direction, points downward).</summary>
        Bottom
    }
}
