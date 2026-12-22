using CyA.Source.Core;
using CyA.Source.Module.Atlas.Definition;
using CyA.Source.Module.Atlas.Packer.Packing;

namespace CyA.Source.Module.Atlas.Packer;

/// <summary>
/// Deterministically packs RGBA8 sources into pages. Each source is downsampled independently
/// before its mip level is copied into the page, preventing cross-region mip contamination.
/// </summary>
internal static class AtlasPacker
{
    public static PackedAtlas Pack(AtlasDefinition definition, IEnumerable<AtlasSourceTexture> sourceTextures)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(sourceTextures);

        AtlasSourceTexture[] sources = sourceTextures
            .OrderByDescending(static source => Math.Max(source.Width, source.Height))
            .ThenByDescending(static source => (ulong)source.Width * source.Height)
            .ThenBy(static source => source.Id, StringComparer.Ordinal)
            .ToArray();
        if (sources.Length == 0)
            return new PackedAtlas(Array.Empty<AtlasPage>(), new Dictionary<string, AtlasRegion>());

        ValidateSources(sources);
        int alignment = 1 << definition.MaxMipLevel;
        int padding = AlignUp(Math.Max(definition.Padding, alignment), alignment);
        List<PageLayout> layouts = PackLayouts(sources, definition, padding, alignment);

        Dictionary<string, AtlasRegion> regions = new();
        for (int pageIndex = 0; pageIndex < layouts.Count; pageIndex++)
        {
            PageLayout layout = layouts[pageIndex];
            foreach (Placement placement in layout.Placements)
            {
                int contentX = placement.X + padding;
                int contentY = placement.Y + padding;
                int sourceMaxMip = FloorLog2((int)Math.Max(placement.Source.Width, placement.Source.Height));
                int safeMip = Math.Min(definition.MaxMipLevel, Math.Min(sourceMaxMip, FloorLog2(Math.Max(1, padding))));
                var region = new AtlasRegion(
                    placement.Source.Id,
                    definition.Id,
                    pageIndex,
                    new AtlasPixelRect(placement.X, placement.Y, placement.Width, placement.Height),
                    new AtlasPixelRect(contentX, contentY, (int)placement.Source.Width, (int)placement.Source.Height),
                    new AtlasUvTransform(
                        (float)contentX / layout.Width,
                        (float)contentY / layout.Height,
                        (float)placement.Source.Width / layout.Width,
                        (float)placement.Source.Height / layout.Height),
                    placement.Source.Width,
                    placement.Source.Height,
                    safeMip);
                if (!regions.TryAdd(region.TextureId, region))
                    throw new InvalidOperationException($"Duplicate source texture ID '{region.TextureId}' in atlas '{definition.Id}'.");
            }
        }

        AtlasPage[] pages = layouts.Select(layout => BuildPage(layout, definition.MaxMipLevel, padding)).ToArray();
        return new PackedAtlas(pages, regions);
    }

    private static void ValidateSources(IReadOnlyList<AtlasSourceTexture> sources)
    {
        HashSet<string> ids = new();
        foreach (AtlasSourceTexture source in sources)
        {
            if (!IDSwapper.TryParse(source.Id, out _)) throw new ArgumentException("Atlas source IDs must be valid.", nameof(sources));
            if (!ids.Add(source.Id)) throw new ArgumentException($"Duplicate atlas source ID '{source.Id}'.", nameof(sources));
            if (source.Width == 0 || source.Height == 0 || source.Width > int.MaxValue || source.Height > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(sources), $"Texture '{source.Id}' has invalid dimensions.");
            ulong expectedBytes = (ulong)source.Width * source.Height * 4;
            if ((ulong)source.Rgba8.Length != expectedBytes)
                throw new ArgumentException($"Texture '{source.Id}' must contain exactly {expectedBytes} RGBA8 bytes.", nameof(sources));
        }
    }

    private static List<PageLayout> PackLayouts(AtlasSourceTexture[] sources, AtlasDefinition definition, int padding, int alignment)
    {
        List<PageLayout> pages = new();
        PageLayout? page = null;
        int x = 0, y = 0, rowHeight = 0;
        foreach (AtlasSourceTexture source in sources)
        {
            int width = AlignUp(checked((int)source.Width + 2 * padding), alignment);
            int height = AlignUp(checked((int)source.Height + 2 * padding), alignment);
            if (width > definition.MaxWidth || height > definition.MaxHeight)
                throw new InvalidOperationException($"Texture '{source.Id}' does not fit the configured atlas page dimensions.");

            if (page is null)
            {
                page = new PageLayout();
                pages.Add(page);
            }
            if (x + width > definition.MaxWidth)
            {
                x = 0;
                y += rowHeight;
                rowHeight = 0;
            }
            if (y + height > definition.MaxHeight)
            {
                page = new PageLayout();
                pages.Add(page);
                x = 0;
                y = 0;
                rowHeight = 0;
            }

            page!.Placements.Add(new Placement(source, x, y, width, height));
            x += width;
            rowHeight = Math.Max(rowHeight, height);
            page.Width = Math.Max(page.Width, x);
            page.Height = Math.Max(page.Height, y + height);
        }

        foreach (PageLayout layout in pages)
        {
            layout.Width = AlignUp(layout.Width, alignment);
            layout.Height = AlignUp(layout.Height, alignment);
        }
        return pages;
    }

    private static AtlasPage BuildPage(PageLayout layout, int maxMipLevel, int padding)
    {
        List<AtlasMipLevel> levels = new(maxMipLevel + 1);
        for (int mip = 0; mip <= maxMipLevel; mip++)
        {
            int scale = 1 << mip;
            int width = Math.Max(1, layout.Width >> mip);
            int height = Math.Max(1, layout.Height >> mip);
            byte[] pixels = new byte[checked(width * height * 4)];
            foreach (Placement placement in layout.Placements)
            {
                int sourceWidth = Math.Max(1, (int)placement.Source.Width >> mip);
                int sourceHeight = Math.Max(1, (int)placement.Source.Height >> mip);
                byte[] sourceMip = Downsample(placement.Source, mip, sourceWidth, sourceHeight);
                int pageX = placement.X / scale;
                int pageY = placement.Y / scale;
                int pad = padding / scale;
                int allocatedWidth = placement.Width / scale;
                int allocatedHeight = placement.Height / scale;

                for (int py = 0; py < allocatedHeight; py++)
                for (int px = 0; px < allocatedWidth; px++)
                {
                    int sourceX = Math.Clamp(px - pad, 0, sourceWidth - 1);
                    int sourceY = Math.Clamp(py - pad, 0, sourceHeight - 1);
                    int from = (sourceY * sourceWidth + sourceX) * 4;
                    int to = ((pageY + py) * width + pageX + px) * 4;
                    Buffer.BlockCopy(sourceMip, from, pixels, to, 4);
                }
            }
            levels.Add(new AtlasMipLevel((uint)width, (uint)height, pixels));
        }
        return new AtlasPage(levels);
    }

    private static byte[] Downsample(AtlasSourceTexture source, int mip, int targetWidth, int targetHeight)
    {
        byte[] current = source.Rgba8.ToArray();
        int width = (int)source.Width;
        int height = (int)source.Height;
        for (int level = 0; level < mip; level++)
        {
            int nextWidth = Math.Max(1, width >> 1);
            int nextHeight = Math.Max(1, height >> 1);
            byte[] next = new byte[checked(nextWidth * nextHeight * 4)];
            for (int y = 0; y < nextHeight; y++)
            for (int x = 0; x < nextWidth; x++)
            {
                int alphaSum = 0, redWeighted = 0, greenWeighted = 0, blueWeighted = 0;
                int redTransparent = 0, greenTransparent = 0, blueTransparent = 0, count = 0;
                for (int oy = 0; oy < 2; oy++)
                for (int ox = 0; ox < 2; ox++)
                {
                    int sx = Math.Min(width - 1, x * 2 + ox);
                    int sy = Math.Min(height - 1, y * 2 + oy);
                    int from = (sy * width + sx) * 4;
                    int alpha = current[from + 3];
                    alphaSum += alpha;
                    redWeighted += current[from] * alpha;
                    greenWeighted += current[from + 1] * alpha;
                    blueWeighted += current[from + 2] * alpha;
                    redTransparent += current[from];
                    greenTransparent += current[from + 1];
                    blueTransparent += current[from + 2];
                    count++;
                }
                int to = (y * nextWidth + x) * 4;
                next[to] = (byte)(alphaSum == 0 ? (redTransparent + count / 2) / count : (redWeighted + alphaSum / 2) / alphaSum);
                next[to + 1] = (byte)(alphaSum == 0 ? (greenTransparent + count / 2) / count : (greenWeighted + alphaSum / 2) / alphaSum);
                next[to + 2] = (byte)(alphaSum == 0 ? (blueTransparent + count / 2) / count : (blueWeighted + alphaSum / 2) / alphaSum);
                next[to + 3] = (byte)((alphaSum + count / 2) / count);
            }
            current = next;
            width = nextWidth;
            height = nextHeight;
        }

        if (width != targetWidth || height != targetHeight)
            throw new InvalidOperationException("Internal atlas mip dimensions are inconsistent.");
        return current;
    }

    private static int AlignUp(int value, int alignment)
        => checked((value + alignment - 1) / alignment * alignment);

    private static int FloorLog2(int value)
    {
        int result = 0;
        while (value > 1) { value >>= 1; result++; }
        return result;
    }

    private sealed class PageLayout
    {
        public List<Placement> Placements { get; } = new();
        public int Width { get; set; }
        public int Height { get; set; }
    }

    private sealed record Placement(AtlasSourceTexture Source, int X, int Y, int Width, int Height);
}
