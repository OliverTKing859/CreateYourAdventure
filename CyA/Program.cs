using CyA.Source;
using TKingEngine.API.Core.Engine;

namespace CyA
{
    /// <summary>
    /// Application entry point responsible for bootstrapping the TKingEngine runtime.
    /// </summary>
    /// <remarks>
    /// This is the first executed code of the application.
    /// It activates the engine through the public API contract and starts the main game
    /// loop using the provided game implementation (<see cref="CyAGame"/>).
    ///
    /// The game owns no path knowledge: configuration folders are resolved by the engine.
    /// Keep this class minimal. All initialization logic belongs to the engine or the game.
    /// </remarks>
    internal class Program
    {
        /// <summary>
        /// Main entry point of the application.
        /// </summary>
        /// <remarks>
        /// Starts the engine and hands over control to the runtime loop.
        /// </remarks>
        public static void Main()
        {
            Engine.Start(new CyAGame());
        }
    }
}
