# CyA Texture Pipeline Decisions

## Atlas ownership and content registration

Atlas definitions are game-owned resources. CyA parses the `schemaVersion`/`atlas` JSON object and registers the immutable definition through the generic custom-resource extension on TKE's existing `IContentRegistry`. TKE does not know atlas categories such as `block`, `item`, `entity`, or `gui`.

CyA enumerates only the explicit mounted directory in the atlas definition. The asset loader applies the same mount-root and `modded/`-before-`base/` precedence as normal asset loads, de-duplicates logical paths, and returns a stable ordinal ordering. Texture-definition IDs are mapped to discovered image paths through the frozen texture registry; images without definitions get a deterministic atlas-local ID and remain available for future content references.

## Packing and mip safety

The first packer uses a deterministic shelf layout sorted by descending maximum dimension, descending area, then ordinal resource ID. It supports multiple fixed-maximum pages and does not rotate inputs. Packing rectangles and page dimensions are aligned to the configured mip scale.

Each source is downsampled independently for each mip level. RGBA color is filtered with alpha weighting, then edge pixels are extended through the configured gutter before copying into the page. A global GPU blit is not used for atlas pages: the authored per-region mip chain is uploaded level-by-level. This prevents neighboring source regions from contributing to a region's mip texels.

Atlas UVs address the content rectangle, not the gutter. `ChunkModelMeshBuilder` maps local face UVs with `atlasUV = regionMin + localUV * regionSize`. Rotation remains disabled, so no rotated UV transform is needed.

`AtlasRegion.RestrictSampler` clamps the material-slot Max-LOD and anisotropy using the actual gutter and the source region's available mip depth. This can reduce anisotropy or LOD for small gutters; callers must not bypass this for atlas-backed materials.

## Runtime sampler ownership

Mag, min, mipmap filtering, address modes, max LOD, and anisotropy are represented by the generic public `TextureSamplerSettings` type. Materials retain settings per slot, allowing one image to be shared with different profiles. TKE normalizes settings against image mip depth and device anisotropy support, and the existing `TextureManager` owns a descriptor-keyed sampler cache.

Cached samplers are retained until `TextureManager` disposal after `GraphicsDevice.WaitIdle`; this avoids destroying a sampler still referenced by an in-flight frame. CyA queues all profiles needed by its material slots with `IAssets.PrepareTextureSamplers`. TKE creates them on the render thread as one preparation batch and completes a ticket only after all creations succeed. CyA persists and changes material snapshots only after that ticket succeeds; failures leave the previous material configuration active. The next frame submission binds the prepared samplers, while earlier in-flight frames keep their prior resource sets and samplers.

## Known scope boundaries

- Atlas output is currently generated in memory and uploaded as texture pages. The optional `output` URI is metadata; generated PNG/metadata files are not written to disk.
- Texture-array images and array-layer binding are not part of this block-atlas implementation.
- Runtime settings persistence is game-owned and writes `GameSettings.toml`; it does not write `EngineSettingsOverride.toml`.
- A CyA options widget is not part of the current UI API. CyA exposes `ApplyGraphicsSettings` and `GraphicsSettingsChangeResult` for an options layer to call and poll.
