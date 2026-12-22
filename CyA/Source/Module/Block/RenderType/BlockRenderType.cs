namespace CyA.Source.Module.Block.RenderType
{
    /// <summary>
    /// Defines how a block should be rendered.
    /// Determines render pass assignment, alpha blending, depth testing, and sorting.
    /// </summary>
    public enum BlockRenderType : byte
    {
        /// <summary>Not rendered at all — skipped during mesh generation. Used exclusively for air blocks.</summary>
        Invisible,

        /// <summary>Solid opaque blocks with no transparency. Examples: dirt, stone, wood, ores, bricks.</summary>
        Opaque,

        /// <summary>Fully transparent blocks with alpha blending. Examples: glass, stained glass, ice.</summary>
        Transparent,

        /// <summary>Blocks with binary transparency (alpha testing, no blending). Examples: leaves, flowers, tall grass.</summary>
        Cutout,

        /// <summary>Combination of cutout and transparent rendering. Used for debug/fallback visuals.</summary>
        TransparentCutout,

        /// <summary>Animated fluids with transparency and distortion effects. Examples: water, lava.</summary>
        Liquid,

        /// <summary>Fully custom rendering pipeline for modded blocks.</summary>
        Custom
    }
}
