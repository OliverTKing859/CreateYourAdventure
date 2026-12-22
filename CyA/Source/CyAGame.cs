using CyA.Source.Core;
using CyA.Source.Module.Atlas.Registry;
using CyA.Source.Module.Atlas.Registry.Registration.Block;
using CyA.Source.Module.Block.Registry;
using CyA.Source.Module.Camera.Movement;
using CyA.Source.Module.Configuration;
using CyA.Source.Module.Configuration.Settings;
using CyA.Source.Module.Graphics.Controller;
using CyA.Source.Module.Input.Assignment.Gameplay;
using CyA.Source.Module.Material;
using CyA.Source.Module.Material.Registry;
using CyA.Source.Module.Model.Registry;
using CyA.Source.Module.Texture;
using CyA.Source.Module.Texture.Registry;
using CyA.Source.Module.UI;
using CyA.Source.Module.Window.ToggleMode;
using CyA.Source.Module.World.Chunk.Build;
using TKingEngine.API.Core.Game;
using TKingEngine.API.Infrastructure.Logger.Category;
using TKingEngine.API.Module.Cursor.Modes;
using TKingEngine.API.Module.Material;
using TKingEngine.API.Module.Shader;
using TKingEngine.API.Module.Window;

using TKingEngine.Mathematics.Albredo;
using TKingEngine.Mathematics.Albredo.Vector3;

namespace CyA.Source
{
    /// <summary>
    ///     Public game implementation for "Create your Adventure".
    /// </summary>
    /// <remarks>
    ///     CyAGame is the game-level orchestrator: it sequences engine lifecycle, content
    ///     registration and finalization across the content domains, module initialization, and
    ///     the per-frame update dispatch. Domain implementation lives in the CyA modules; this
    ///     class invokes their module-facing operations and retains Logger/diagnostic behavior,
    ///     window-mode orchestration, render submission, and the engine settings contracts.
    /// </remarks>
    internal sealed class CyAGame : IGame, IGameConfigurable, IGameSettingsConsumer, IGameSettingsProvider
    {
        private IGameContext _game = null!;

        // Configuration state.
        private readonly GameSettings _gameSettings = new();
        private CyAConfig _configuration = CyAConfig.Defaults;

        // Window-mode transition orchestration.
        private WindowMode? _pendingWindowMode;

        // Content domains.
        private readonly ModelRegistry _models = new();
        private readonly TextureRegistry _textures = new();
        private readonly MaterialRegistry _materials = new();
        private readonly BlockRegistry _blocks = new();
        private readonly AtlasRegistry _atlases = new();

        // Module runtime services.
        private readonly TextureAssets _textureAssets;
        private readonly MaterialAssets _materialAssets = new();
        private readonly BlockAtlas _blockAtlas;
        private readonly GraphicsSettingsController _graphics;
        private readonly ChunkBuildPipeline _chunkBuildPipeline;
        private readonly CameraMovement _cameraMovement = new();
        private readonly DebugOverlay _debugOverlay = new();
        private readonly WindowModeToggle _windowModeToggle = new();

        public CyAGame()
        {
            _textureAssets = new TextureAssets(_textures);
            _blockAtlas = new BlockAtlas(_atlases, _textureAssets);
            _graphics = new GraphicsSettingsController(_gameSettings, _materialAssets, _blockAtlas);
            _chunkBuildPipeline = new ChunkBuildPipeline(_blocks, _models, _materials, _textureAssets, _blockAtlas, _materialAssets);
        }

        public void Initialize(IGameContext game)
        {
            ArgumentNullException.ThrowIfNull(game);

            this._game = game;

            // Engine-facing module initialization.
            _textureAssets.Initialize(game);
            _materialAssets.Initialize(game);
            _blockAtlas.Initialize(game);
            _graphics.Initialize(game);

            // Content registration: each domain owns its own pipeline.
            _models.RegisterContent(game);
            _textureAssets.RegisterContent();
            _materials.RegisterContent(game);
            _blocks.RegisterContent(game);
            _atlases.RegisterContent(game);

            // Finalization: model resolution, block finalization, and registry freeze.
            EnsureRegistered(_models.ResolveAll());
            EnsureRegistered(_blocks.Finalize("createyouradventure:air", _models, _materials));
            _materials.Freeze();
            _models.Freeze();
            _textures.Freeze();
            _atlases.Freeze();

            if (game.Configuration.TryGet<IGameConfiguration>(
                    out IGameConfiguration? startupConfiguration))
            {
                _configuration = CyAConfig.From(startupConfiguration!);
            }

            var cubeRegistration = game.Shader.RegisterGraphicsProgram(
                new GraphicsShaderProgramDefinition(
                    new ShaderProgramId("game:cube"),
                    new ShaderStageSource("shaders/cube/cube.vert"),
                    new ShaderStageSource("shaders/cube/cube.frag")));
            if (!cubeRegistration.Succeeded || cubeRegistration.Resource is null)
            {
                string diagnostics = string.Join(
                    Environment.NewLine,
                    cubeRegistration.Diagnostics.Values.Select(static diagnostic =>
                        $"[{diagnostic.Code}] {diagnostic.Message}"));
                throw new InvalidOperationException(
                    $"The cube shader program could not be registered.{Environment.NewLine}{diagnostics}");
            }
            IShaderProgram cubeProgram = cubeRegistration.Resource;

            // Texture and atlas construction.
            _textureAssets.ConfigureFallbackTexture();
            _blockAtlas.Build();

            // Chunk construction and mesh preparation (Chunk domain).
            _chunkBuildPipeline.Build(game, cubeProgram, _gameSettings.Current.Graphics);

            GameplayInputAssignment.Assign(game.Input);
            game.Cursor.SetCursorMode(CursorMode.Locked);

            // DEBUG POSITION
            game.Camera.Position = new Vec3F<float>(8f, 19f, 44f);

            game.Logger.Info(
                LogCategory.Game,
                nameof(CyAGame),
                $"Initialized successfully (chunk distance: {_configuration.World.ChunkDistance})"
            );
        }

        private static void EnsureRegistered(RegistrationResult result)
        {
            if (!result.Succeeded)
                throw new InvalidOperationException($"Content registration failed: {result.Diagnostic?.Code}: {result.Diagnostic?.Message}");
        }

        public void Configure(GameConfig config)
        {
            ArgumentNullException.ThrowIfNull(config);
            _cameraMovement.Configure(config.CameraInput);
        }

        public void ConfigureSettings(IGameConfiguration settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            _gameSettings.Apply(settings);
            _cameraMovement.Configure(CameraMovement.CreateInputConfiguration(_gameSettings.Current));
        }

        public IGameConfiguration GetSettings() => _gameSettings.Export();

        /// <summary>Result of the most recent runtime graphics-settings request.</summary>
        public RuntimeSettingsChangeResult GraphicsSettingsChangeResult => _graphics.ChangeResult;

        /// <summary>Returns the effective device-supported anisotropy for one material texture slot.</summary>
        public int GetEffectiveAnisotropy(IMaterial material, string slot)
            => _materialAssets.GetEffectiveAnisotropy(material, slot);

        /// <summary>Applies and persists CyA graphics settings across the active material slots.</summary>
        public RuntimeSettingsChangeResult ApplyGraphicsSettings(CyAGraphicsSettings requested)
            => _graphics.ApplyGraphicsSettings(requested);

        public void Update()
        {
            _graphics.Update();
            _pendingWindowMode = _windowModeToggle.Update(_game, _pendingWindowMode);
            _pendingWindowMode = _cameraMovement.Update(_game, _gameSettings.Current.Camera, _pendingWindowMode);

            TestInputLogger.HandleDebugToggles(_game);

            _debugOverlay.Update(_game);

            // The chunk meshes are local to chunk (0, 0, 0), which is also its world origin.
            foreach (var renderable in _chunkBuildPipeline.Renderables)
                _game.Renderer.Submit(renderable.Mesh, renderable.Material,
                    Mat4x4<float>.CreateTranslation(new Vec3F<float>(0f, 0f, 0f)));

            TestInputLogger.HandleDebugInput(_game);
        }

        public void FixedUpdate()
        { }
    }
}