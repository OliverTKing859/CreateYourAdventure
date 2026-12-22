namespace CyA.Source.Module.Texture.Definition;

/// <summary>
/// Maps a logical texture identity to an explicitly mounted asset path.
/// </summary>
/// <param name="Id">The canonical texture identifier.</param>
/// <param name="AssetPath">The mounted asset path, for example <c>game://textures/blocks/dirt.png</c>.</param>
public sealed record TextureDefinition(string Id, string AssetPath);