using System.Collections.Generic;
using TKingEngine.API.Module.Texture;

namespace CyA.Source.Module.Configuration.Settings
{
    internal sealed class CyASettings : TKingEngine.API.Core.Game.IGameConfiguration
    {
        public CyASettings(CameraSettings camera, CyAGraphicsSettings graphics)
        {
            Camera = camera ?? throw new ArgumentNullException(nameof(camera));
            Graphics = graphics ?? throw new ArgumentNullException(nameof(graphics));
        }

        public CameraSettings Camera { get; }
        public CyAGraphicsSettings Graphics { get; }

        public IReadOnlyDictionary<string, object?> Values
            => new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["camera"] = new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["invert_x"] = Camera.InvertX,
                    ["invert_y"] = Camera.InvertY,
                    ["sensitivity"] = Camera.Sensitivity
                },
                ["graphics"] = new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["mipmap_strength"] = Graphics.MipmapStrength,
                    ["mipmap_filter"] = Graphics.MipmapFilter.ToString(),
                    ["anisotropy"] = Graphics.Anisotropy,
                    ["magnification_filter"] = Graphics.MagnificationFilter.ToString(),
                    ["minification_filter"] = Graphics.MinificationFilter.ToString()
                }
            };

        public bool TryGet<T>(string section, string key, out T value)
        {
            value = default!;
            object? raw = section.ToLowerInvariant() switch
            {
                "camera" => key.ToLowerInvariant() switch
                {
                    "invert_x" => Camera.InvertX,
                    "invert_y" => Camera.InvertY,
                    "sensitivity" => Camera.Sensitivity,
                    _ => null
                },
                "graphics" => key.ToLowerInvariant() switch
                {
                    "mipmap_strength" => Graphics.MipmapStrength,
                    "mipmap_filter" => Graphics.MipmapFilter.ToString(),
                    "anisotropy" => Graphics.Anisotropy,
                    "magnification_filter" => Graphics.MagnificationFilter.ToString(),
                    "minification_filter" => Graphics.MinificationFilter.ToString(),
                    _ => null
                },
                _ => null
            };

            if (raw is T typed)
            {
                value = typed;
                return true;
            }

            return false;
        }

        public static CyASettings Defaults
            => new(new CameraSettings(false, false, 0.0025f), CyAGraphicsSettings.Defaults);

        public static CyASettings From(TKingEngine.API.Core.Game.IGameConfiguration settings)
        {
            bool invertX = settings.TryGet("camera", "invert_x", out bool configuredInvertX)
                && configuredInvertX;
            bool invertY = settings.TryGet("camera", "invert_y", out bool configuredInvertY)
                && configuredInvertY;
            float sensitivity = settings.TryGet("camera", "sensitivity", out float configuredSensitivity)
                ? configuredSensitivity
                : 0.0025f;

            int mipmapStrength = settings.TryGet("graphics", "mipmap_strength", out int configuredMipStrength)
                ? configuredMipStrength : CyAGraphicsSettings.Defaults.MipmapStrength;
            int anisotropy = settings.TryGet("graphics", "anisotropy", out int configuredAnisotropy)
                ? configuredAnisotropy : CyAGraphicsSettings.Defaults.Anisotropy;
            TextureMipmapFilter mipmapFilter = ReadEnum(settings, "mipmap_filter", CyAGraphicsSettings.Defaults.MipmapFilter);
            TextureFilter magnificationFilter = ReadEnum(settings, "magnification_filter", CyAGraphicsSettings.Defaults.MagnificationFilter);
            TextureFilter minificationFilter = ReadEnum(settings, "minification_filter", CyAGraphicsSettings.Defaults.MinificationFilter);

            if (sensitivity <= 0f)
                throw new InvalidOperationException(
                    "Camera sensitivity must be greater than zero.");

            return new CyASettings(
                new CameraSettings(invertX, invertY, sensitivity),
                new CyAGraphicsSettings(mipmapStrength, mipmapFilter, anisotropy, magnificationFilter, minificationFilter));
        }

        private static TEnum ReadEnum<TEnum>(TKingEngine.API.Core.Game.IGameConfiguration settings, string key, TEnum fallback)
            where TEnum : struct, Enum
        {
            if (!settings.TryGet("graphics", key, out string configured)) return fallback;
            return Enum.TryParse(configured, true, out TEnum parsed) && Enum.IsDefined(parsed)
                ? parsed
                : throw new InvalidOperationException($"Invalid graphics setting '{key}' value '{configured}'.");
        }
    }
}
