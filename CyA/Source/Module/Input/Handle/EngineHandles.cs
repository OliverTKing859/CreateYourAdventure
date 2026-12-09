namespace CyA.Source.Module.Input.Handle
{
    /// <summary>
    ///     Compile-time-safe handles for all actions registered in the "Engine" input map.
    /// </summary>
    /// <remarks>
    ///     These handles reference the default engine actions registered via
    ///     <c>InputRegistry.RegisterEngineDefault()</c>.
    ///
    ///     For game-specific actions, create a separate handle class per map:
    ///     <code>
    ///         public static class GameplayHandles { ... }
    ///         public static class UIHandles       { ... }
    ///     </code>
    /// </remarks>
    internal static class EngineHandles
    {
        // ════════════════════════════════════════════════════════════
        // MAP
        // ════════════════════════════════════════════════════════════
        /// <summary>
        ///     The name of the Engine input map.
        /// </summary>
        public const string Map = "Engine";

    }
}
