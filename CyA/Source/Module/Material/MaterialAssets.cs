using TKingEngine.API.Core.Game;
using TKingEngine.API.Module.Material;
using TKingEngine.API.Module.Shader;
using TKingEngine.API.Module.Texture;

namespace CyA.Source.Module.Material;

/// <summary>
/// Runtime face of the Material domain: render material creation, material-to-section mapping,
/// managed material tracking, and effective anisotropy evaluation for material texture slots.
/// </summary>
/// <remarks>
/// Managed materials are the materials whose texture samplers follow the runtime graphics
/// settings; the Graphics module iterates this collection during settings transactions.
/// </remarks>
internal sealed class MaterialAssets
{
    private readonly List<IMaterial> _managedMaterials = new();
    private readonly Dictionary<(string Material, int Page), int> _materialIndices = new();
    private IGameContext _game = null!;

    public void Initialize(IGameContext game) => _game = game;

    /// <summary>The materials whose texture samplers follow the runtime graphics settings.</summary>
    public IReadOnlyList<IMaterial> ManagedMaterials => _managedMaterials;

    /// <summary>
    /// Returns the material section index for the given material/page pair, creating the render
    /// material lazily on first use. The creation factory runs only when the material is created.
    /// </summary>
    public int GetOrCreateMaterial(string materialId, int page, IShaderProgram shader,
        Func<(ITexture Texture, TextureSamplerSettings Sampler)> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        var key = (materialId, page);
        if (_materialIndices.TryGetValue(key, out int existing))
            return existing;
        (ITexture texture, TextureSamplerSettings sampler) = create();
        IMaterial material = _game.Material.Create($"{materialId}@page_{page}", shader);
        material.SetTexture("Albedo", texture, sampler);
        int index = _managedMaterials.Count;
        _materialIndices.Add(key, index);
        _managedMaterials.Add(material);
        return index;
    }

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
}