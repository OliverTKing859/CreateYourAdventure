using CyA.Source;
using System.IO;
using TKingEngine.API.Core.Game;

namespace CyA
{
    /// <summary>
    /// Application entry point responsible for bootstrapping the TKingEngine runtime.
    /// </summary>
    /// <remarks>
    /// This is the first executed code of the application.
    /// It initializes the engine and starts the main game loop
    /// using the provided game implementation (<see cref="CyAGame"/>).
    ///
    /// Keep this class minimal. All initialization logic should be handled
    /// inside the engine or the game implementation.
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
            TKingEngine.Root.Engine.TKingEngine.Start(
                new CyAGame(),
                new GameConfig
                {
                    ProjectRootPath = ResolveProjectRoot()
                }
            );

        }

        private static string ResolveProjectRoot()
        {
            DirectoryInfo? directory = new(AppContext.BaseDirectory);

            while (directory is not null)
            {
                if (directory.GetFiles("*.csproj").Length > 0
                    && (Directory.Exists(Path.Combine(directory.FullName, "Config"))
                        || Directory.Exists(Path.Combine(directory.FullName, "options"))))
                    return directory.FullName;

                directory = directory.Parent;
            }

            return AppContext.BaseDirectory;
        }
    }
}
