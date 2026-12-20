using TKingEngine.API.Core.Game;
using TKingEngine.API.Module.Assets;
using TKingEngine.API.Infrastructure.Logger.Category;
using TKingEngine.API.Module.Cursor.Modes;
using TKingEngine.API.Module.Camera;
using TKingEngine.API.Module.Input.Action.Type;
using TKingEngine.API.Module.Input.Action.Handle;
using TKingEngine.API.Module.Input.Mapping.Axis;
using TKingEngine.API.Module.Input.Mapping.Gamepad;
using TKingEngine.API.Module.Input.Mapping.Keyboard;
using TKingEngine.API.Module.Input.Mapping.Mouse;
using TKingEngine.API.Module.Material;
using TKingEngine.API.Module.Mesh;
using TKingEngine.API.Module.Shader;
using TKingEngine.API.Module.Texture;
using TKingEngine.API.Module.Window;

using TKingEngine.Mathematics.Albredo;
using TKingEngine.Mathematics.Albredo.Vector2;
using TKingEngine.Mathematics.Albredo.Vector3;

using System.Runtime.InteropServices;
using System.Text.Json;

using CyA.Source.Module.Input.Context;
using CyA.Source.Module.Input.Handle;

using TKingEngine.API.Module.Mesh.Element;
using TKingEngine.API.Module.Mesh.Element.Format;
using CyA.Source.Module.Configuration;
using CyA.Source.Module.Configuration.Settings;
using CyA.Source.Module.Chunk;
using CyA.Source.Module.Atlas;
using CyA.Source.Module.Block;
using CyA.Source.Module.Resource;
using MaterialDefinition = CyA.Source.Module.Resource.MaterialDefinition;
using TextureDefinition = CyA.Source.Module.Resource.TextureDefinition;

namespace CyA.Source
{
    /// <summary>
    ///     Public game implementation for "Create your Adventure".
    /// </summary>
    internal sealed class CyAGame : IGame, IGameConfigurable, IGameSettingsConsumer, IGameSettingsProvider
    {
        private const float MaxSpeed = 8f;
        private const float SprintMultiplier = 2.5f;
        private const float VerticalSpeed = 6f;
        private const float HorizontalAccelerationRate = 12f;
        private const float HorizontalDecelerationRate = 6f;
        private const float VerticalAccelerationRate = 20f;
        private const float VerticalDecelerationRate = 9f;
        private const float CameraLookSmoothing = 18f;

        private IGameContext _game = null!;
        private Vec3F<float> _velocity;
        private Vec2F<float> _smoothedLookDelta;
        private bool _cameraInputBlocked;
        private WindowMode? _pendingWindowMode;
        private long _diagnosticUpdateSequence;
        private CameraInputConfiguration _cameraInputConfiguration = new();
        private CyAConfig _configuration = CyAConfig.Defaults;
        private CyASettings _settings = CyASettings.Defaults;
        // Previous RGB triangle reference path retained for regression testing.
        // private IMesh triangleMesh = null!;
        private IMesh _cubeMesh = null!;
        // private IMaterial triangleMaterial = null!;
        private IMaterial _cubeMaterial = null!;
        private Chunk     _testChunk  = null!;
        private readonly List<(IMesh Mesh, IMaterial Material)> _chunkSections = new();
        private ContentRegistry _content = null!;
        private IReadOnlyResourceRegistry<AtlasDefinition> _atlasDefinitions = null!;
        private readonly Dictionary<string, ResourceId> _textureIdsByAssetPath = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<ResourceId, AtlasRegion> _blockAtlasRegions = new();
        private readonly List<ITexture> _blockAtlasPages = new();
        private readonly List<IMaterial> _managedMaterials = new();
        private PendingGraphicsSettingsChange? _pendingGraphicsSettings;
        private RuntimeSettingsChangeResult _graphicsSettingsResult = new(RuntimeSettingsChangeStatus.NoChange);

        public void Initialize(IGameContext game)
        {
            ArgumentNullException.ThrowIfNull(game);

            this._game = game;

            _content = new ContentRegistry();
            RegisterContent(_content.RegisterModelJson, "engine://models/blocks/cube_all.json", "tke");
            RegisterContent(_content.RegisterModelJson, "game://models/blocks/grass_block.json", "createyouradventure");
            foreach (MountedAssetFile textureDefinitionFile in game.Assets.EnumerateFiles("game://textures/blocks", "*.json"))
            {
                string json = game.Assets.LoadText(textureDefinitionFile.AssetPath);
                EnsureRegistered(_content.RegisterTextureJson(
                    json,
                    new ResourceProvenance(ReadProvider(json), textureDefinitionFile.AssetPath)));
            }
            foreach (ResourceDefinitionEntry<TextureDefinition> entry in _content.Textures.GetEntries())
                _textureIdsByAssetPath[entry.Definition.AssetPath] = entry.Id;
            foreach (string name in new[] { "stone", "dirt", "grass_top", "grass_side" })
                RegisterContent(_content.RegisterMaterialJson, $"game://materials/blocks/{name}.json", "createyouradventure");
            foreach (string name in new[] { "air", "stone", "dirt", "grass_block" })
                RegisterContent(_content.RegisterBlockJson, $"game://blocks/{name}.json", "createyouradventure");
            foreach (MountedAssetFile atlasFile in game.Assets.EnumerateFiles("game://atlases", "*.json"))
            {
                string atlasJson = game.Assets.LoadText(atlasFile.AssetPath);
                EnsureRegistered(AtlasDefinition.RegisterMountedJson(
                    _content,
                    atlasJson,
                    atlasFile.AssetPath));
            }
            EnsureRegistered(_content.Finalize(ResourceId.Parse("createyouradventure:air")));
            _atlasDefinitions = _content.GetCustomResources<AtlasDefinition>();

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
            ConfigureFallbackTexture();
            BuildBlockAtlas();
            TextureResolution dirtResolution = game.Assets.ResolveTexture("game://textures/blocks/dirt.png");
            if (dirtResolution.IsFallback)
                game.Logger.Warn(LogCategory.Game, nameof(CyAGame), $"Dirt texture unavailable: {dirtResolution.Diagnostic}");
            ITexture dirtTexture = dirtResolution.Texture;

            _cubeMesh = game.Mesh.Create(
                "TestCube",
                MemoryMarshal.AsBytes(CreateCubeVertices().AsSpan()).ToArray(),
                MemoryMarshal.AsBytes(CreateCubeIndices().AsSpan()).ToArray(),
                new MeshVertexElement("POSITION", 3, MeshVertexElementFormat.Float32, 0, 0),
                new MeshVertexElement("NORMAL", 3, MeshVertexElementFormat.Float32, 12, 1),
                new MeshVertexElement("UV", 2, MeshVertexElementFormat.Float32, 24, 2)
            );

            _cubeMaterial = game.Material.Create("CubeDirt", cubeProgram);
            _cubeMaterial.SetTexture("Albedo", dirtTexture, _settings.Graphics.ToSamplerSettings());
            _managedMaterials.Add(_cubeMaterial);

            // +Y is up: grass, three dirt layers, then stone.
            _testChunk = new Chunk(new ChunkCoord(0, 0, 0));
            ushort grass = RequireBlockId("createyouradventure:grass_block");
            ushort dirt = RequireBlockId("createyouradventure:dirt");
            ushort stone = RequireBlockId("createyouradventure:stone");
            for (int cx = 0; cx < Chunk.Size; cx++)
            for (int cy = 0; cy < Chunk.Size; cy++)
            for (int cz = 0; cz < Chunk.Size; cz++)
                _testChunk.SetBlock(cx, cy, cz, cy == 15 ? grass : cy >= 12 ? dirt : stone);

            var (visuals, materials) = CreateChunkVisuals(cubeProgram);
            _managedMaterials.AddRange(materials);
            var sections = ChunkModelMeshBuilder.Build(_testChunk,
                new ChunkNeighborContext(null, null, null, null, null, null), visuals, materials.Count);
            int chunkVertexCount = 0;
            int chunkIndexCount = 0;
            foreach (var section in sections)
            {
                chunkVertexCount += section.Vertices.Length / 32;
                chunkIndexCount += section.Indices.Length / sizeof(uint);
                IMesh mesh = game.Mesh.Create($"TestChunk_0_0_0_{section.Material}", section.Vertices, section.Indices,
                    new MeshVertexElement("POSITION", 3, MeshVertexElementFormat.Float32, 0, 0),
                    new MeshVertexElement("NORMAL", 3, MeshVertexElementFormat.Float32, 12, 1),
                    new MeshVertexElement("UV", 2, MeshVertexElementFormat.Float32, 24, 2));
                _chunkSections.Add((mesh, materials[section.Material]));
            }
            int chunkFaceCount = chunkIndexCount / 6;

            game.Logger.Info(
                LogCategory.Game,
                nameof(CyAGame),
                $"Test chunk mesh built: {chunkFaceCount} faces, {chunkVertexCount} vertices, {chunkIndexCount} indices.");
            // ─────────────────────────────────────────────────────────────────────────

            game.Input.Register.CreateMap("Gameplay", 50);

            game.Input.Register.Action("Gameplay", "MoveForward", InputActionType.Held)
                .AddKey(KeyCode.W)
                .AddGamepad(GamepadButton.DPadUp)
                .AddAxis(GamepadAxis.LeftStickY);

            game.Input.Register.Action("Gameplay", "MoveBackward", InputActionType.Held)
                .AddKey(KeyCode.S)
                .AddGamepad(GamepadButton.DPadDown)
                .AddAxis(GamepadAxis.LeftStickY);

            game.Input.Register.Action("Gameplay", "MoveLeft", InputActionType.Held)
                .AddKey(KeyCode.A)
                .AddGamepad(GamepadButton.DPadLeft)
                .AddAxis(GamepadAxis.LeftStickX);

            game.Input.Register.Action("Gameplay", "MoveRight", InputActionType.Held)
                .AddKey(KeyCode.D)
                .AddGamepad(GamepadButton.DPadRight)
                .AddAxis(GamepadAxis.LeftStickX);

            game.Input.Register.Action("Gameplay", "Sprint", InputActionType.Held)
                .AddKey(KeyCode.LeftShift)
                .AddGamepad(GamepadButton.Y);

            game.Input.Register.Action("Gameplay", "MoveUp", InputActionType.Held)
                .AddKey(KeyCode.Space)
                .AddGamepad(GamepadButton.RightBumper);

            game.Input.Register.Action("Gameplay", "MoveDown", InputActionType.Held)
                .AddKey(KeyCode.LeftControl)
                .AddGamepad(GamepadButton.LeftBumper);

            game.Input.Register.Action("Gameplay", "Jump", InputActionType.Pressed)
                .AddKey(KeyCode.Space)
                .AddGamepad(GamepadButton.LeftStick);

            game.Input.Register.Action("Gameplay", "Attack", InputActionType.Pressed)
                .AddMouse(MouseButton.Left)
                .AddGamepad(GamepadButton.RightStick);

            game.Input.Register.Action("Gameplay", "MoveUpDouble", InputActionType.DoublePress)
                .AddKey(KeyCode.V);

            game.Input.Register.Action("Gameplay", "Inventar", InputActionType.DoublePress)
                .AddKey(KeyCode.I);

            game.Input.Register.Action("Gameplay", "MoveUpLong", InputActionType.LongPress)
                .AddKey(KeyCode.C);

            game.Input.Register.Action("Gameplay", "ToggleCursorLock", InputActionType.Held)
                .AddKey(KeyCode.Escape);

            game.Input.Register.Action("Gameplay", "Debug", InputActionType.Held)
                .AddKey(KeyCode.F3, KeyCode.G);

            game.Input.Register.Action("Gameplay", "ToggleWindowMode", InputActionType.Pressed)
                .AddKey(KeyCode.F11);

            game.Input.Register.Action("Gameplay", "DebugVertices", InputActionType.Pressed)
                .AddKey(KeyCode.F9);

            game.Input.Register.Action("Gameplay", "DebugIndices", InputActionType.Pressed)
                .AddKey(KeyCode.F10);

            game.Input.Register.Action("Gameplay", "DebugTextures", InputActionType.Pressed)
                .AddKey(KeyCode.F8);

            game.Input.RegisterMapSet(InputContexts.Gameplay, "Gameplay");
            game.Input.SetActionMapSet(InputContexts.Gameplay);
            game.Cursor.SetCursorMode(CursorMode.Locked);
            game.Camera.Position = new Vec3F<float>(8f, 19f, 44f);

            game.Logger.Info(
                LogCategory.Game,
                nameof(CyAGame),
                $"Initialized successfully (chunk distance: {_configuration.World.ChunkDistance})"
            );
        }

        private void RegisterContent(Func<string, ResourceProvenance, RegistrationResult> register, string path, string provider)
            => EnsureRegistered(register(_game.Assets.LoadText(path), new ResourceProvenance(provider, path)));

        private static string ReadProvider(string json)
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(json);
                string? id = document.RootElement.GetProperty("id").GetString();
                return id is not null && ResourceId.TryParse(id, out ResourceId parsed)
                    ? parsed.Namespace
                    : "game";
            }
            catch (JsonException)
            {
                return "game";
            }
            catch (KeyNotFoundException)
            {
                return "game";
            }
            catch (InvalidOperationException)
            {
                return "game";
            }
        }

        private static void EnsureRegistered(RegistrationResult result)
        {
            if (!result.Succeeded)
                throw new InvalidOperationException($"Content registration failed: {result.Diagnostic?.Code}: {result.Diagnostic?.Message}");
        }

        private ushort RequireBlockId(string id)
            => _content.Blocks.TryGetRuntimeId(ResourceId.Parse(id), out var value)
                ? value.Value : throw new InvalidOperationException($"Block '{id}' was not registered.");

        private void ConfigureFallbackTexture()
        {
            TextureResolution fallback = _game.Assets.ResolveTexture("game://textures/blocks/debug_block.png");
            if (fallback.IsFallback)
                _game.Logger.Warn(LogCategory.Game, nameof(CyAGame), $"Debug texture unavailable: {fallback.Diagnostic}");
            else
                _game.Assets.SetFallbackTexture(fallback.Texture);
        }

        private void BuildBlockAtlas()
        {
            ResourceId atlasId = ResourceId.Parse("createyouradventure:block");
            if (!_atlasDefinitions.TryGet(atlasId, out AtlasDefinition definition))
                throw new InvalidOperationException($"Block atlas '{atlasId}' is not registered.");

            string sourcePrefix = definition.Source.TrimEnd('/') + "/";
            List<AtlasSourceTexture> sources = new();
            foreach (MountedAssetFile file in _game.Assets.EnumerateFiles(definition.Source, "*.png"))
            {
                if (!file.AssetPath.StartsWith(sourcePrefix, StringComparison.OrdinalIgnoreCase))
                    continue;
                string relativePath = Path.ChangeExtension(file.AssetPath[sourcePrefix.Length..], null)
                    .Replace('\\', '/')
                    .ToLowerInvariant();
                ResourceId textureId = _textureIdsByAssetPath.TryGetValue(file.AssetPath, out ResourceId registeredId)
                    ? registeredId
                    : new ResourceId(atlasId.Namespace, $"{definition.Type}/{relativePath}");
                TextureImageData image = _game.Assets.LoadTextureImage(file.AssetPath);
                TextureImageMipLevel level0 = image.MipLevels[0];
                sources.Add(new AtlasSourceTexture(textureId, level0.Width, level0.Height, level0.Rgba8));
            }

            if (sources.Count == 0)
                throw new InvalidOperationException($"Block atlas '{atlasId}' source '{definition.Source}' contains no PNG textures.");

            PackedAtlas packed = AtlasPacker.Pack(definition, sources);
            for (int pageIndex = 0; pageIndex < packed.Pages.Count; pageIndex++)
            {
                AtlasPage page = packed.Pages[pageIndex];
                TextureImageMipLevel[] levels = page.MipLevels
                    .Select(static mip => new TextureImageMipLevel(mip.Width, mip.Height, mip.Rgba8))
                    .ToArray();
                TextureImageData image = new(TKingEngine.API.Module.Texture.Format.TextureFormat.Rgba8Unorm, levels);
                _blockAtlasPages.Add(_game.Assets.CreateTexture(
                    $"generated:{atlasId}/page_{pageIndex}", image));
            }

            foreach ((ResourceId textureId, AtlasRegion region) in packed.Regions)
                _blockAtlasRegions.Add(textureId, region);
        }

        private (ChunkBlockVisual[] Visuals, List<IMaterial> Materials) CreateChunkVisuals(IShaderProgram shader)
        {
            var visuals = new ChunkBlockVisual[_content.Blocks.Count];
            var materials = new List<IMaterial>();
            var materialIndices = new Dictionary<(ResourceId Material, int Page), int>();
            for (int id = 0; id < visuals.Length; id++)
            {
                if (!_content.Blocks.TryGet(new BlockRuntimeId(checked((ushort)id)), out BlockDefinition block))
                    throw new InvalidOperationException($"Block runtime ID {id} is not registered.");
                var faces = new ChunkFaceVisual[Enum.GetValues<ModelFace>().Length];
                if (block.Model is ResourceId modelId)
                {
                    if (!_content.TryGetResolvedModel(modelId, out var model))
                        throw new InvalidOperationException($"Model '{modelId}' is not resolved.");
                    foreach (var (direction, face) in model.Faces)
                    {
                        ResourceId materialId = block.Materials[face.MaterialSlot];
                        if (!_content.Materials.TryGet(materialId, out MaterialDefinition definition))
                            throw new InvalidOperationException($"Material '{materialId}' is not registered.");
                        ResourceId textureId = definition.Textures["albedo"];
                        AtlasRegion? atlasRegion = _blockAtlasRegions.TryGetValue(textureId, out AtlasRegion? foundRegion)
                            ? foundRegion : null;
                        int atlasPage = atlasRegion?.Page ?? -1;
                        var materialKey = (materialId, atlasPage);
                        if (!materialIndices.TryGetValue(materialKey, out int materialIndex))
                        {
                            ITexture materialTexture;
                            if (atlasPage >= 0)
                                materialTexture = _blockAtlasPages[atlasPage];
                            else
                            {
                                TextureResolution texture = _content.Textures.TryGet(textureId, out var textureDefinition)
                                    ? _game.Assets.ResolveTexture(textureDefinition.AssetPath)
                                    : new TextureResolution(_game.Assets.GetFallbackTexture(), textureId.ToString(), true, "Texture resource is not registered.");
                                if (texture.IsFallback)
                                    _game.Logger.Warn(LogCategory.Game, nameof(CyAGame), $"Texture '{textureId}' missing: {texture.Diagnostic}");
                                materialTexture = texture.Texture;
                            }
                            IMaterial material = _game.Material.Create($"{materialId}@page_{atlasPage}", shader);
                            TextureSamplerSettings samplerSettings = _settings.Graphics.ToSamplerSettings();
                            if (atlasRegion is not null)
                                samplerSettings = atlasRegion.RestrictSampler(samplerSettings);
                            material.SetTexture("Albedo", materialTexture, samplerSettings);
                            materialIndex = materials.Count;
                            materialIndices.Add(materialKey, materialIndex);
                            materials.Add(material);
                        }
                        ModelFaceDefinition meshFace = face;
                        if (atlasRegion is not null)
                        {
                            AtlasRegion region = atlasRegion;
                            (float u0, float v0) = region.Uv.Transform(face.U0, face.V0);
                            (float u1, float v1) = region.Uv.Transform(face.U1, face.V1);
                            meshFace = new ModelFaceDefinition(face.MaterialSlot, u0, v0, u1, v1);
                        }
                        faces[(int)direction] = new ChunkFaceVisual(materialIndex, meshFace);
                    }
                }
                visuals[id] = new ChunkBlockVisual(block.RenderType == BlockRenderType.Custom, block.Occlusion == "full", faces);
            }
            return (visuals, materials);
        }

        public void Configure(GameConfig config)
        {
            ArgumentNullException.ThrowIfNull(config);
            _cameraInputConfiguration = config.CameraInput;
        }

        public void ConfigureSettings(IGameConfiguration settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            this._settings = CyASettings.From(settings);
            _cameraInputConfiguration = new CameraInputConfiguration
            {
                InvertX = this._settings.Camera.InvertX,
                InvertY = this._settings.Camera.InvertY
            };
        }

        public IGameConfiguration GetSettings()
        {
            if (_settings.Camera.Sensitivity <= 0f)
                throw new InvalidOperationException(
                    "Camera sensitivity must be greater than zero before saving.");

            return _settings;
        }

        /// <summary>Result of the most recent runtime graphics-settings request.</summary>
        public RuntimeSettingsChangeResult GraphicsSettingsChangeResult => _graphicsSettingsResult;

        /// <summary>Returns the effective device-supported anisotropy for one material texture slot.</summary>
        public int GetEffectiveAnisotropy(IMaterial material, string slot)
        {
            ArgumentNullException.ThrowIfNull(material);
            ArgumentException.ThrowIfNullOrWhiteSpace(slot);
            if (!material.Textures.TryGetValue(slot, out ITexture? texture))
                throw new KeyNotFoundException($"Material '{material.Name}' has no texture slot '{slot}'.");
            TextureSamplerSettings settings = material.TextureSampling.TryGetValue(slot, out TextureSamplerSettings? configured)
                ? configured
                : TextureSamplerSettings.FromLegacyFilter(texture.Filter);
            TextureSamplerCapabilities capabilities = _game.Assets.GetTextureSamplerCapabilities();
            if (settings.Anisotropy == 0f || !capabilities.AnisotropySupported)
                return 0;
            foreach (int candidate in new[] { 16, 8, 4, 2 })
                if (candidate <= settings.Anisotropy && candidate <= capabilities.MaximumAnisotropy)
                    return candidate;
            return 0;
        }

        /// <summary>Applies and persists CyA graphics settings across the active material slots.</summary>
        public RuntimeSettingsChangeResult ApplyGraphicsSettings(CyAGraphicsSettings requested)
        {
            ArgumentNullException.ThrowIfNull(requested);
            if (_pendingGraphicsSettings is not null)
                return _graphicsSettingsResult;
            if (requested.ToSamplerSettings() == _settings.Graphics.ToSamplerSettings())
                return _graphicsSettingsResult = new RuntimeSettingsChangeResult(RuntimeSettingsChangeStatus.NoChange);

            try
            {
                List<SamplerSlotChange> changes = new();
                foreach (IMaterial material in _managedMaterials)
                foreach ((string slot, ITexture texture) in material.Textures)
                {
                    TextureSamplerSettings previous = material.TextureSampling.TryGetValue(slot, out TextureSamplerSettings? configured)
                        ? configured
                        : TextureSamplerSettings.FromLegacyFilter(texture.Filter);
                    TextureSamplerSettings next = RestrictForAtlas(texture, requested.ToSamplerSettings());
                    changes.Add(new SamplerSlotChange(material, slot, texture, previous, next));
                }

                ITextureSamplerPreparation preparation = _game.Assets.PrepareTextureSamplers(
                    changes.Select(static change => change.Next).Distinct().ToArray());
                _pendingGraphicsSettings = new PendingGraphicsSettingsChange(requested, changes, preparation);
                return _graphicsSettingsResult = new RuntimeSettingsChangeResult(
                    RuntimeSettingsChangeStatus.Pending,
                    "Requested samplers are being prepared on the render thread.");
            }
            catch (Exception exception)
            {
                return _graphicsSettingsResult = new RuntimeSettingsChangeResult(RuntimeSettingsChangeStatus.Failed, exception.Message);
            }
        }

        private TextureSamplerSettings RestrictForAtlas(ITexture texture, TextureSamplerSettings requested)
        {
            int page = _blockAtlasPages.FindIndex(candidate => ReferenceEquals(candidate, texture));
            if (page < 0)
                return requested;
            foreach (AtlasRegion region in _blockAtlasRegions.Values.Where(region => region.Page == page))
                requested = region.RestrictSampler(requested);
            return requested;
        }

        private void CompletePendingGraphicsSettings()
        {
            PendingGraphicsSettingsChange? pending = _pendingGraphicsSettings;
            if (pending is null || !pending.Preparation.IsCompleted)
                return;
            _pendingGraphicsSettings = null;

            if (!pending.Preparation.Succeeded)
            {
                _graphicsSettingsResult = new RuntimeSettingsChangeResult(
                    RuntimeSettingsChangeStatus.Failed,
                    pending.Preparation.Error ?? "Sampler preparation failed.");
                return;
            }

            CyASettings previous = _settings;
            _settings = new CyASettings(previous.Camera, pending.Requested);
            RuntimeSettingsChangeResult persistence = _game.Settings.Persist();
            if (persistence.Status is not (RuntimeSettingsChangeStatus.Applied or RuntimeSettingsChangeStatus.NoChange))
            {
                _settings = previous;
                _graphicsSettingsResult = persistence;
                return;
            }

            try
            {
                foreach (SamplerSlotChange change in pending.Changes)
                    change.Material.SetTexture(change.Slot, change.Texture, change.Next);
                _graphicsSettingsResult = new RuntimeSettingsChangeResult(RuntimeSettingsChangeStatus.Applied);
            }
            catch (Exception exception)
            {
                foreach (SamplerSlotChange change in pending.Changes)
                    change.Material.SetTexture(change.Slot, change.Texture, change.Previous);
                _settings = previous;
                _game.Settings.Persist();
                _graphicsSettingsResult = new RuntimeSettingsChangeResult(RuntimeSettingsChangeStatus.Failed, exception.Message);
            }
        }

        public void Update()
        {
            CompletePendingGraphicsSettings();
            long updateSequence = ++_diagnosticUpdateSequence;
            Vec3F<float> cameraPositionBefore = _game.Camera.Position;
            var cameraRotationBefore = _game.Camera.Rotation;
            Vec2F<double> inputDeltaBefore = _game.Input.MouseDelta;
            bool blockedBefore = _cameraInputBlocked;
            if (_game.Input.IsActionPressed(GameplayHandles.ToggleWindowMode))
            {
                WindowMode nextMode = _game.Window.Mode switch
                {
                    WindowMode.Windowed => WindowMode.BorderlessWindowed,
                    WindowMode.BorderlessWindowed => WindowMode.Fullscreen,
                    WindowMode.Fullscreen => WindowMode.BorderlessFullscreen,
                    _ => WindowMode.Windowed
                };

                RuntimeSettingsChangeResult result = _game.Settings.UpdateWindow(
                    new WindowSettingsChange { Mode = nextMode });
                if (result.Status is RuntimeSettingsChangeStatus.Applied
                    or RuntimeSettingsChangeStatus.Pending)
                {
                    _pendingWindowMode = nextMode;
                    _game.Input.MouseDeltaControl();
                }
                if (result.Status is not RuntimeSettingsChangeStatus.Applied
                    and not RuntimeSettingsChangeStatus.Pending
                    and not RuntimeSettingsChangeStatus.NoChange)
                {
                    _game.Logger.Error(
                        LogCategory.Game,
                        nameof(CyAGame),
                        $"Could not apply window mode '{nextMode}'. "
                        + $"Status: {result.Status}. "
                        + $"Reason: {result.Message ?? "No reason was provided."}");
                }
            }

            UpdateCamera();

            // F8 = textures, F9 = triangle-edge overlay, F10 = index markers.
            if (_game.Input.IsActionPressed(GameplayHandles.DebugVertices))
                _game.Graphics.ToggleVertices();

            if (_game.Input.IsActionPressed(GameplayHandles.DebugIndices))
                _game.Graphics.ToggleIndices();

            if (_game.Input.IsActionPressed(GameplayHandles.DebugTextures))
                _game.Graphics.ToggleTextures();

            // ── CyA left-wing overlay ─────────────────────────────────────────────
            Vec3F<float> camPos = _game.Camera.Position;
            long blockX = (long)MathF.Floor(camPos.X);
            long blockY = (long)MathF.Floor(camPos.Y);
            long blockZ = (long)MathF.Floor(camPos.Z);
            long chunkX = (long)Math.Floor((double)camPos.X / Chunk.Size);
            long chunkY = (long)Math.Floor((double)camPos.Y / Chunk.Size);
            long chunkZ = (long)Math.Floor((double)camPos.Z / Chunk.Size);
            int  localX = (int)(blockX - chunkX * Chunk.Size);
            int  localY = (int)(blockY - chunkY * Chunk.Size);
            int  localZ = (int)(blockZ - chunkZ * Chunk.Size);

            _game.UI.SetGamePanel(new (string Label, string Value)[]
            {
                ("Block",  $"{blockX}, {blockY}, {blockZ}"),
                ("Chunk",  $"{chunkX}, {chunkY}, {chunkZ}"),
                ("Local",  $"{localX}, {localY}, {localZ}"),
            });
            // ────────────────────────────────────────────────────────────────

            if (updateSequence % 60 == 0)
            {
                _game.Logger.Trace(LogCategory.Game, nameof(CyAGame),
                    $"DIAGNOSTIC CAMERA | UpdateSequence={updateSequence} | WindowMode={_game.Window.Mode} | " +
                    $"WindowFocused={_game.Window.IsFocused} | CameraPosition={_game.Camera.Position} | " +
                    $"CameraRotation={_game.Camera.Rotation} | Velocity={_velocity} | " +
                    $"SmoothedLookDelta={_smoothedLookDelta} | CameraInputBlocked={_cameraInputBlocked} | " +
                    $"CameraInputBlockedChanged={blockedBefore != _cameraInputBlocked} | " +
                    $"CameraStateChanged={!cameraPositionBefore.Equals(_game.Camera.Position) || !cameraRotationBefore.Equals(_game.Camera.Rotation)} | " +
                    $"InputSequence={_game.Time.UpdateSequence} | InputMouseDelta={inputDeltaBefore} | " +
                    $"DeltaTime={_game.Time.DeltaTime:F6} | FixedDeltaTime={_game.Time.FixedDeltaTime:F6} | " +
                    $"TotalTime={_game.Time.TotalTime:F6} | Thread={Environment.CurrentManagedThreadId}");
            }

            // The chunk mesh is local to chunk (0, 0, 0), which is also its world origin.
            foreach (var section in _chunkSections)
                _game.Renderer.Submit(section.Mesh, section.Material,
                    Mat4x4<float>.CreateTranslation(new Vec3F<float>(0f, 0f, 0f)));

            if (_game.Input.IsActionPressed(GameplayHandles.Inventar))
            {
                _game.Logger.Info(LogCategory.Game, nameof(CyAGame), "Inventar");

                if (_game.Cursor.GetCursorMode() == CursorMode.Locked)
                {
                    _game.Cursor.SetCursorMode(CursorMode.Visible);
                    _game.Logger.Info(LogCategory.Game, nameof(CyAGame), "Cursor NORMAL");
                }
                else
                {
                    _game.Cursor.SetCursorMode(CursorMode.Locked);
                    _game.Logger.Info(LogCategory.Game, nameof(CyAGame), "Cursor LOCKED");
                }
            }

            if (_game.Input.IsActionDoublePressed(GameplayHandles.MoveUpDouble))
                _game.Logger.Info(LogCategory.Game, nameof(CyAGame), "DOUBLE JUMP");

            if (_game.Input.IsActionLongPressed(GameplayHandles.MoveUpLong))
                _game.Logger.Info(LogCategory.Game, nameof(CyAGame), "LONG JUMP");

            if (_game.Input.IsActionHeld(GameplayHandles.Debug))
                _game.Logger.Info(LogCategory.Game, nameof(CyAGame), "F3");
        }

        private void UpdateCamera()
        {
            if (_pendingWindowMode is WindowMode pendingMode)
            {
                if (_game.Window.Mode != pendingMode)
                {
                    _velocity = Vec3F<float>.Zero;
                    _smoothedLookDelta = Vec2F<float>.Zero;
                    _game.Input.MouseDeltaControl();
                    _cameraInputBlocked = true;
                    return;
                }

                _pendingWindowMode = null;
                _velocity = Vec3F<float>.Zero;
                _smoothedLookDelta = Vec2F<float>.Zero;
                _game.Input.MouseDeltaControl();
                _cameraInputBlocked = false;
                return;
            }

            bool inputAllowed = _game.Window.IsFocused
                              && _game.Cursor.GetCursorMode() == CursorMode.Locked;
            if (!inputAllowed)
            {
                _velocity = Vec3F<float>.Zero;
                _smoothedLookDelta = Vec2F<float>.Zero;

                if (!_cameraInputBlocked)
                {
                    _game.Input.MouseDeltaControl();
                    _cameraInputBlocked = true;
                }

                return;
            }

            if (_cameraInputBlocked)
            {
                _game.Input.MouseDeltaControl();
                _cameraInputBlocked = false;
                return;
            }

            float forward = Axis(GameplayHandles.MoveForward, GameplayHandles.MoveBackward);
            float right = Axis(GameplayHandles.MoveRight, GameplayHandles.MoveLeft);
            float up = Axis(GameplayHandles.MoveUp, GameplayHandles.MoveDown);

            Vec3F<float> groundForward = ProjectToGround(
                _game.Camera.Rotation.RotateVector(-Vec3F<float>.UnitZ));
            Vec3F<float> groundRight = ProjectToGround(
                _game.Camera.Rotation.RotateVector(Vec3F<float>.UnitX));

            float horizontalLength = MathF.Sqrt(forward * forward + right * right);
            if (horizontalLength > 1f)
            {
                forward /= horizontalLength;
                right /= horizontalLength;
            }

            Vec3F<float> targetVelocity =
                (groundForward * forward + groundRight * right)
                * (_game.Input.IsActionHeld(GameplayHandles.Sprint)
                    ? MaxSpeed * SprintMultiplier
                    : MaxSpeed)
                + Vec3F<float>.UnitY * (up * VerticalSpeed);

            float deltaTime = (float)Math.Max(0d, _game.Time.DeltaTime);
            _velocity = new Vec3F<float>(
                Approach(
                    _velocity.X,
                    targetVelocity.X,
                    deltaTime,
                    HorizontalAccelerationRate,
                    HorizontalDecelerationRate),
                Approach(
                    _velocity.Y,
                    targetVelocity.Y,
                    deltaTime,
                    VerticalAccelerationRate,
                    VerticalDecelerationRate),
                Approach(
                    _velocity.Z,
                    targetVelocity.Z,
                    deltaTime,
                    HorizontalAccelerationRate,
                    HorizontalDecelerationRate));
            _game.Camera.Move(_velocity * deltaTime);

            float smoothing = 1f - MathF.Exp(-CameraLookSmoothing * deltaTime);
            float yawSign = _cameraInputConfiguration.InvertX ? 1f : -1f;
            float pitchSign = _cameraInputConfiguration.InvertY ? 1f : -1f;

            Vec2F<float> targetLookDelta = new(
                (float)_game.Input.MouseDelta.X * _settings.Camera.Sensitivity * yawSign,
                (float)_game.Input.MouseDelta.Y * _settings.Camera.Sensitivity * pitchSign);
            _smoothedLookDelta = Vec2F<float>.Lerp(
                _smoothedLookDelta,
                targetLookDelta,
                smoothing);

            _game.Camera.RotateYaw(
                _smoothedLookDelta.X);
            _game.Camera.RotatePitch(
                _smoothedLookDelta.Y);
        }

        private float Axis(InputActionHandle positive, InputActionHandle negative)
            => (_game.Input.IsActionHeld(positive) ? 1f : 0f)
             - (_game.Input.IsActionHeld(negative) ? 1f : 0f);

        private static float Approach(
            float current,
            float target,
            float deltaTime,
            float accelerationRate,
            float decelerationRate)
        {
            float rate = MathF.Abs(target) > 0.0001f
                ? accelerationRate
                : decelerationRate;
            float interpolation = 1f - MathF.Exp(-rate * deltaTime);
            return current + (target - current) * interpolation;
        }

        private static Vec3F<float> ProjectToGround(Vec3F<float> direction)
            => new Vec3F<float>(direction.X, 0f, direction.Z).Normalize();

        private static float[] CreateCubeVertices()
        {
            List<float> vertices = new(24 * 8);
            AddFace(vertices, new Vec3F<float>(0f, 0f, -1f),
                (-0.5f, -0.5f, -0.5f, 1f, 1f), (-0.5f, 0.5f, -0.5f, 1f, 0f),
                (0.5f, 0.5f, -0.5f, 0f, 0f), (0.5f, -0.5f, -0.5f, 0f, 1f));
            AddFace(vertices, new Vec3F<float>(0f, 0f, 1f),
                (-0.5f, -0.5f, 0.5f, 0f, 1f), (0.5f, -0.5f, 0.5f, 1f, 1f),
                (0.5f, 0.5f, 0.5f, 1f, 0f), (-0.5f, 0.5f, 0.5f, 0f, 0f));
            AddFace(vertices, new Vec3F<float>(-1f, 0f, 0f),
                (-0.5f, -0.5f, 0.5f, 1f, 1f), (-0.5f, 0.5f, 0.5f, 1f, 0f),
                (-0.5f, 0.5f, -0.5f, 0f, 0f), (-0.5f, -0.5f, -0.5f, 0f, 1f));
            AddFace(vertices, new Vec3F<float>(1f, 0f, 0f),
                (0.5f, -0.5f, -0.5f, 1f, 1f), (0.5f, 0.5f, -0.5f, 1f, 0f),
                (0.5f, 0.5f, 0.5f, 0f, 0f), (0.5f, -0.5f, 0.5f, 0f, 1f));
            // Top: V is explicitly oriented from north (-Z) to south (+Z).
            AddFace(vertices, new Vec3F<float>(0f, 1f, 0f),
                (-0.5f, 0.5f, -0.5f, 0f, 0f), (-0.5f, 0.5f, 0.5f, 0f, 1f),
                (0.5f, 0.5f, 0.5f, 1f, 1f), (0.5f, 0.5f, -0.5f, 1f, 0f));
            AddFace(vertices, new Vec3F<float>(0f, -1f, 0f),
                (-0.5f, -0.5f, 0.5f, 0f, 1f), (-0.5f, -0.5f, -0.5f, 0f, 0f),
                (0.5f, -0.5f, -0.5f, 1f, 0f), (0.5f, -0.5f, 0.5f, 1f, 1f));
            return vertices.ToArray();
        }

        private static uint[] CreateCubeIndices()
        {
            uint[] indices = new uint[36];
            for (uint face = 0; face < 6; face++)
            {
                uint offset = face * 4;
                int index = (int)(face * 6);
                indices[index++] = offset;
                indices[index++] = offset + 1;
                indices[index++] = offset + 2;
                indices[index++] = offset + 2;
                indices[index++] = offset + 3;
                indices[index] = offset;
            }
            return indices;
        }

        private static void AddFace(
            List<float> vertices,
            Vec3F<float> normal,
            (float X, float Y, float Z, float U, float V) a,
            (float X, float Y, float Z, float U, float V) b,
            (float X, float Y, float Z, float U, float V) c,
            (float X, float Y, float Z, float U, float V) d)
        {
            foreach (var vertex in new[] { a, b, c, d })
                vertices.AddRange([vertex.X, vertex.Y, vertex.Z, normal.X, normal.Y, normal.Z, vertex.U, vertex.V]);
        }

        private sealed record SamplerSlotChange(
            IMaterial Material,
            string Slot,
            ITexture Texture,
            TextureSamplerSettings Previous,
            TextureSamplerSettings Next);

        private sealed record PendingGraphicsSettingsChange(
            CyAGraphicsSettings Requested,
            IReadOnlyList<SamplerSlotChange> Changes,
            ITextureSamplerPreparation Preparation);

        public void FixedUpdate()
        { }
    }
}
