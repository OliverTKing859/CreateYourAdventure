using TKingEngine.API.Module.Input.Action.Handle;

namespace CyA.Source.Module.Input.Handle
{
    internal static class GameplayHandles
    {
        // ════════════════════════════════════════════════════════════
        // MAP
        // ════════════════════════════════════════════════════════════
        public const string Map = "Gameplay";

        // ════════════════════════════════════════════════════════════
        // MOVEMENT
        // ════════════════════════════════════════════════════════════
        public static readonly InputActionHandle MoveForward  = new(Map, "MoveForward");
        public static readonly InputActionHandle MoveBackward = new(Map, "MoveBackward");
        public static readonly InputActionHandle MoveLeft     = new(Map, "MoveLeft");
        public static readonly InputActionHandle MoveRight    = new(Map, "MoveRight");

        public static readonly InputActionHandle MoveUp       = new(Map, "MoveUp");
        public static readonly InputActionHandle MoveDown     = new(Map, "MoveDown");

        public static readonly InputActionHandle Jump         = new(Map, "Jump");

        public static readonly InputActionHandle Sprint       = new(Map, "Sprint");

        // ════════════════════════════════════════════════════════════
        // INVENTAR
        // ════════════════════════════════════════════════════════════
        public static readonly InputActionHandle Inventar = new(Map, "Inventar");

        // ════════════════════════════════════════════════════════════
        // INTERACT
        // ════════════════════════════════════════════════════════════
        public static readonly InputActionHandle Attack = new(Map, "Attack");

        // ════════════════════════════════════════════════════════════
        // SPECIAL
        // ════════════════════════════════════════════════════════════
        public static readonly InputActionHandle MoveUpDouble = new(Map, "MoveUpDouble");
        public static readonly InputActionHandle MoveUpLong   = new(Map, "MoveUpLong");

        // ════════════════════════════════════════════════════════════
        // SYSTEM
        // ════════════════════════════════════════════════════════════
        public static readonly InputActionHandle ToggleCursorLock = new(Map, "ToggleCursorLock");
        public static readonly InputActionHandle Debug            = new(Map, "Debug");
        public static readonly InputActionHandle ToggleWindowMode  = new(Map, "ToggleWindowMode");

        // ════════════════════════════════════════════════════════════
        // DEBUG
        // ════════════════════════════════════════════════════════════
        public static readonly InputActionHandle DebugVertices  = new("Gameplay", "DebugVertices");
        public static readonly InputActionHandle DebugWireframe = new("Gameplay", "DebugWireframe");
        public static readonly InputActionHandle DebugTextures  = new("Gameplay", "DebugTextures");
    }
}
